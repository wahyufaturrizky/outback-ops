using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Outback.Api.Features.Assistant;

/// <summary>What a model said. <c>Message</c> goes back into the conversation as it is when the model asked for tools.</summary>
public record ModelReply(string Provider, string Model, JsonObject Message, int InputTokens, int OutputTokens);

/// <summary>
/// The only class that talks to language models. Ollama and most hosted providers accept the same request format, so
/// changing model is configuration. When one fails, the next takes over and the failing one rests for a minute.
/// </summary>
public class ModelGateway(AssistantSettings settings, IHttpClientFactory clients, ILogger<ModelGateway> log)
{
    public const string Client = "models";
    public const string QuickClient = "models-quick";
    private static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _restingUntil = new();
    private readonly ConcurrentDictionary<string, (bool Reachable, DateTimeOffset At)> _checks = new();

    /// <summary>Null when no model could answer. The caller must be able to help without one.</summary>
    public async Task<ModelReply?> ChatAsync(IEnumerable<JsonNode> messages, IReadOnlyList<JsonNode> tools, CancellationToken ct)
    {
        foreach (var endpoint in settings.Active)
        {
            if (IsResting(endpoint)) continue;
            try
            {
                var body = new JsonObject
                {
                    ["model"] = endpoint.Model,
                    ["messages"] = new JsonArray(messages.Select(m => m.DeepClone()).ToArray()),
                    ["temperature"] = 0,
                    ["max_tokens"] = 400,
                };
                if (tools.Count > 0) body["tools"] = new JsonArray(tools.Select(t => t.DeepClone()).ToArray());
                var answer = await PostAsync(endpoint, "/chat/completions", body, ct);
                var message = answer["choices"]?[0]?["message"] as JsonObject ?? throw new InvalidOperationException("No message in the response.");
                return new ModelReply(endpoint.Name, endpoint.Model, message,
                    answer["usage"]?["prompt_tokens"]?.GetValue<int>() ?? 0, answer["usage"]?["completion_tokens"]?.GetValue<int>() ?? 0);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException)
            {
                RestFor(endpoint, e);
            }
        }
        return null;
    }

    /// <summary>Null when embeddings are off or unavailable. Search then uses words only.</summary>
    public async Task<List<float[]>?> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct)
    {
        var endpoint = settings.Embeddings;
        if (endpoint is null || !endpoint.IsOn || IsResting(endpoint)) return null;
        try
        {
            var answer = await PostAsync(endpoint, "/embeddings",
                new JsonObject { ["model"] = endpoint.Model, ["input"] = new JsonArray(texts.Select(t => (JsonNode)t).ToArray()) }, ct);
            var vectors = (answer["data"] as JsonArray ?? [])
                .Select(row => (row?["embedding"] as JsonArray ?? []).Select(v => v!.GetValue<float>()).ToArray()).ToList();
            if (vectors.Count != texts.Count) throw new InvalidOperationException($"Expected {texts.Count} vectors, got {vectors.Count}.");
            return vectors;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException)
        {
            RestFor(endpoint, e);
            return null;
        }
    }

    /// <summary>The model that would answer next, so the screen can say honestly what it is talking to.</summary>
    public async Task<ModelEndpoint?> CurrentAsync(CancellationToken ct)
    {
        foreach (var endpoint in settings.Active)
            if (!IsResting(endpoint) && await IsReachableAsync(endpoint, ct)) return endpoint;
        return null;
    }

    private async Task<bool> IsReachableAsync(ModelEndpoint endpoint, CancellationToken ct)
    {
        if (_checks.TryGetValue(endpoint.Name, out var last) && last.At + Rest > DateTimeOffset.UtcNow) return last.Reachable;
        bool reachable;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint.Url.TrimEnd('/') + "/models");
            Authorize(request, endpoint);
            using var response = await clients.CreateClient(QuickClient).SendAsync(request, ct);
            reachable = response.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            reachable = false;
        }
        _checks[endpoint.Name] = (reachable, DateTimeOffset.UtcNow);
        return reachable;
    }

    private async Task<JsonNode> PostAsync(ModelEndpoint endpoint, string path, JsonObject body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.Url.TrimEnd('/') + path)
        {
            Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        Authorize(request, endpoint);
        using var response = await clients.CreateClient(Client).SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) ?? throw new InvalidOperationException("Empty response.");
    }

    private static void Authorize(HttpRequestMessage request, ModelEndpoint endpoint)
    {
        if (!string.IsNullOrWhiteSpace(endpoint.ApiKey)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", endpoint.ApiKey);
    }

    private bool IsResting(ModelEndpoint endpoint) => _restingUntil.TryGetValue(endpoint.Name, out var until) && until > DateTimeOffset.UtcNow;

    private void RestFor(ModelEndpoint endpoint, Exception e)
    {
        // The type only: a provider's error text can repeat the question.
        log.LogWarning("Model '{Model}' failed ({Error}). Not using it for {Seconds} seconds.", endpoint.Name, e.GetType().Name, Rest.TotalSeconds);
        _restingUntil[endpoint.Name] = DateTimeOffset.UtcNow + Rest;
    }
}

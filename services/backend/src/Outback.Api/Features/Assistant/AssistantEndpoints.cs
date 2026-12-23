using Outback.Api.Common;

namespace Outback.Api.Features.Assistant;

/// <summary><c>Model</c> is null when answers come from lookups only. Always two suggestions.</summary>
public record AssistantStatus(string? Model, string[] Suggestions);
public record AssistantQuestion(string Question, AssistantTurn[]? Earlier);

public static class AssistantEndpoints
{
    public const string RateLimit = "assistant";
    public const int MaxQuestionsPer10Minutes = 30;

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/assistant").WithTags("Assistant").RequireAuthorization(Permission.ViewOperations);

        g.MapGet("/", async (ModelGateway gateway, AssistantTools tools, CurrentUser me, CancellationToken ct) =>
            new AssistantStatus((await gateway.CurrentAsync(ct))?.Model, tools.Suggestions(me.Role).Select(s => s.Question).ToArray()));

        g.MapPost("/", async (AssistantQuestion input, Assistant assistant, CancellationToken ct) =>
        {
            var question = input.Question?.Trim() ?? "";
            var earlier = input.Earlier ?? [];
            if (question.Length is 0 or > 500) throw AppException.Invalid("Ask a question of up to 500 characters.");
            if (earlier.Length > 3 || earlier.Any(t => t.Question is not { Length: > 0 and <= 500 } || t.Answer is not { Length: > 0 and <= 4000 }))
                throw AppException.Invalid("Send at most the last three questions and answers.");
            return await assistant.AskAsync(question, earlier, ct);
        }).RequireRateLimiting(RateLimit).ProducesProblem(429);
    }
}

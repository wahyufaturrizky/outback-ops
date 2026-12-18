namespace Outback.Api.Features.Assistant;

/// <summary>One server that speaks the OpenAI request format: Ollama, or a hosted provider. An empty URL switches it off.</summary>
public class ModelEndpoint
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";
    public bool IsOn => !string.IsNullOrWhiteSpace(Url) && !string.IsNullOrWhiteSpace(Model);
}

/// <summary>Models in order of preference, and the optional embedding model for search by meaning.</summary>
public class AssistantSettings
{
    public List<ModelEndpoint> Models { get; set; } = [];
    public ModelEndpoint? Embeddings { get; set; }
    public IEnumerable<ModelEndpoint> Active => Models.Where(m => m.IsOn);
}

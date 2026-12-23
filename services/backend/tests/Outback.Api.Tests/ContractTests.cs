using Microsoft.AspNetCore.Mvc.Testing;

namespace Outback.Api.Tests;

[Collection(ApiCollection.Name)]
public class ContractTests(ApiFactory factory)
{
    /// <summary>If this fails, the API changed. Copy the generated file as described in docs/api/README.md.</summary>
    [Fact]
    public async Task Exported_contract_matches_the_code()
    {
        // The document names the host it was asked on, so ask on the address of a local run.
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost:5080") });
        var generated = (await client.GetStringAsync("/openapi/v1.yaml")).ReplaceLineEndings("\n").TrimEnd() + "\n";

        var backend = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(backend.FullName, "Outback.slnx"))) backend = backend.Parent!;
        var output = Directory.CreateDirectory(Path.Combine(backend.FullName, "TestResults"));
        await File.WriteAllTextAsync(Path.Combine(output.FullName, "outback-api.yml"), generated);

        var committed = Path.Combine(backend.FullName, "..", "..", "docs", "api", "outback-api.yml");
        Assert.True(File.Exists(committed), "docs/api/outback-api.yml is missing.");
        Assert.Equal((await File.ReadAllTextAsync(committed)).ReplaceLineEndings("\n"), generated);
    }
}

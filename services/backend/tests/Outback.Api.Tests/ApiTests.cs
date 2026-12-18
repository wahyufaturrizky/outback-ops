using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Outback.Api.Data;

namespace Outback.Api.Tests;

/// <summary>
/// Starts the API in memory against a throwaway database, seeded with the demo data.
/// Needs PostgreSQL: `docker compose up -d` from the repository root, or set TEST_DATABASE.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly string ConnectionString = Environment.GetEnvironmentVariable("TEST_DATABASE")
        ?? "Host=localhost;Port=5433;Database=outback_test;Username=outback;Password=outback";

    public ApiFactory()
    {
        using var db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseNpgsql(ConnectionString).Options);
        db.Database.EnsureDeleted();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Telemetry:Enabled", "false");
        // No language model in these tests: the assistant must work from guides and lookups alone, and answers stay the same each run.
        builder.UseSetting("Assistant:Models:0:Url", "");
        builder.UseSetting("Assistant:Embeddings:Url", "");
    }
}

/// <summary>Every class that talks to the API shares one factory, so only one of them resets the test database.</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "API";
}

[Collection(ApiCollection.Name)]
public class ApiTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private async Task<HttpClient> As(string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Seed.DemoPassword });
        res.EnsureSuccessStatusCode();
        var session = await res.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("token").GetString());
        return client;
    }

    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>(Json);

    private async Task<Guid> WellId(HttpClient client, string code)
    {
        var wells = await client.GetFromJsonAsync<JsonElement>("/api/wells");
        return wells.EnumerateArray().First(w => w.GetProperty("code").GetString() == code).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Wrong_password_is_refused_without_saying_which_part_was_wrong()
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "jack.murray@demo.outback.test", password = "nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("That email and password do not match an account.", (await Body(res)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Work_order_goes_through_engineer_and_supervisor_and_nobody_approves_their_own()
    {
        var jack = await As("jack.murray@demo.outback.test");
        var priya = await As("priya.sharma@demo.outback.test");
        var sarah = await As("sarah.oconnell@demo.outback.test");

        var created = await jack.PostAsJsonAsync("/api/work-orders", new
        {
            wellId = await WellId(jack, "GDG-04"), title = "Check belt tension", description = "Belts squeal on start-up.",
            priority = "Low", type = "Preventive",
        }, Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Body(created)).GetProperty("workOrder").GetProperty("id").GetGuid();

        // The supervisor cannot skip the engineer's review.
        var early = await sarah.PostAsJsonAsync($"/api/work-orders/{id}/approve", new { }, Json);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        // An operator cannot review.
        Assert.Equal(HttpStatusCode.Forbidden, (await jack.PostAsJsonAsync($"/api/work-orders/{id}/review", new { }, Json)).StatusCode);

        var reviewed = await priya.PostAsJsonAsync($"/api/work-orders/{id}/review", new { note = "Agreed" }, Json);
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        var actions = (await Body(await sarah.GetAsync($"/api/work-orders/{id}"))).GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("action").GetString());
        Assert.Contains("approve", actions);

        var approved = await sarah.PostAsJsonAsync($"/api/work-orders/{id}/approve", new { }, Json);
        Assert.Equal("Approved", (await Body(approved)).GetProperty("workOrder").GetProperty("status").GetString());

        // A supervisor who raises a work order still needs another supervisor to approve it.
        var own = await sarah.PostAsJsonAsync("/api/work-orders", new
        {
            wellId = await WellId(sarah, "GDG-04"), title = "Repaint the unit", description = "Rust on the walking beam.", priority = "Low", type = "Preventive",
        }, Json);
        var ownId = (await Body(own)).GetProperty("workOrder").GetProperty("id").GetGuid();
        await priya.PostAsJsonAsync($"/api/work-orders/{ownId}/review", new { }, Json);
        var self = await sarah.PostAsJsonAsync($"/api/work-orders/{ownId}/approve", new { }, Json);
        Assert.Equal(HttpStatusCode.Forbidden, self.StatusCode);
    }

    [Fact]
    public async Task Permit_is_not_checked_when_the_gas_test_is_over_the_limit()
    {
        var jack = await As("jack.murray@demo.outback.test");
        var kirra = await As("kirra.thompson@demo.outback.test");
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var created = await jack.PostAsJsonAsync("/api/permits", new
        {
            wellId = await WellId(jack, "GDG-06"), type = "HotWork", description = "Weld a bracket", hazards = "Ignition", controls = "Fire watch",
            gasTestRequired = false, validFrom = start, validTo = start.AddHours(8),
        }, Json);
        var detail = await Body(created);
        var permit = detail.GetProperty("permit");
        Assert.True(detail.GetProperty("gasTestRequired").GetBoolean(), "Hot work always needs a gas test");

        var id = permit.GetProperty("id").GetGuid();
        var high = await kirra.PostAsJsonAsync($"/api/permits/{id}/hse-check", new { gasTestLelPercent = 14 }, Json);
        Assert.Equal(HttpStatusCode.Conflict, high.StatusCode);

        var ok = await kirra.PostAsJsonAsync($"/api/permits/{id}/hse-check", new { gasTestLelPercent = 0 }, Json);
        Assert.Equal("HseChecked", (await Body(ok)).GetProperty("permit").GetProperty("status").GetString());
    }

    [Fact]
    public async Task New_account_is_a_viewer_until_an_admin_promotes_it_and_the_change_applies_at_once()
    {
        var client = factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/auth/register", new { name = "Ava Reid", email = $"ava.{Guid.NewGuid():N}@example.test", password = "longenough" });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        var session = await Body(reg);
        Assert.Equal("Viewer", session.GetProperty("user").GetProperty("role").GetString());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("token").GetString());

        var order = new { wellId = await WellId(client, "BRG-01"), title = "Look", description = "Look at it", priority = "Low", type = "Preventive" };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/work-orders", order, Json)).StatusCode);

        var tom = await As("tom.nguyen@demo.outback.test");
        var userId = session.GetProperty("user").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await tom.PutAsJsonAsync($"/api/admin/users/{userId}/role", new { role = "FieldOperator" }, Json)).StatusCode);

        // Same token, new role.
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/work-orders", order, Json)).StatusCode);

        var audit = await tom.GetFromJsonAsync<JsonElement>("/api/admin/audit?type=User");
        Assert.Contains(audit.EnumerateArray(), a => a.GetProperty("note").GetString()?.Contains("Viewer → Field operator") == true);
    }

    [Fact]
    public async Task Admins_cannot_change_their_own_role_or_approve_field_work()
    {
        var tom = await As("tom.nguyen@demo.outback.test");
        var me = await tom.GetFromJsonAsync<JsonElement>("/api/auth/me");
        var res = await tom.PutAsJsonAsync($"/api/admin/users/{me.GetProperty("id").GetGuid()}/role", new { role = "Viewer" }, Json);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.DoesNotContain("workorders:approve", me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task Dashboard_and_dyno_card_answer_for_any_signed_in_role()
    {
        var jack = await As("jack.murray@demo.outback.test");
        var dash = await jack.GetFromJsonAsync<JsonElement>("/api/dashboard");
        Assert.Equal(30, dash.GetProperty("wells").GetArrayLength());
        var card = await jack.GetFromJsonAsync<JsonElement>($"/api/wells/{await WellId(jack, "GDG-02")}/dynacard");
        Assert.Equal("FluidPound", card.GetProperty("diagnosis").GetProperty("condition").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/dashboard")).StatusCode);
    }
}

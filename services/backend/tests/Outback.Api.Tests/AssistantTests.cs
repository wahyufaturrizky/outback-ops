using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Outback.Api.Data;
using Outback.Api.Features.Assistant;

namespace Outback.Api.Tests;

public class FigureCheckTests
{
    [Fact]
    public void A_figure_written_differently_still_counts_as_given() =>
        Assert.Empty(Figures.MissingFrom("Oil 2,999 bbl, uptime 83.6%", "We made 2999 bbl at 83.60% uptime."));

    [Fact]
    public void An_invented_figure_is_caught() =>
        Assert.Equal(["3100"], Figures.MissingFrom("Oil 2,999 bbl", "We made 3,100 bbl."));

    [Fact]
    public void Numbers_of_a_list_are_not_figures() =>
        Assert.Empty(Figures.MissingFrom("Slow the unit.", "1. Slow the unit.\n2) Check the fluid level."));
}

[Collection(ApiCollection.Name)]
public class AssistantTests(ApiFactory factory)
{
    private async Task<HttpClient> As(string who)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email = $"{who}@demo.outback.test", password = Seed.DemoPassword });
        var token = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> Ask(HttpClient client, string question)
    {
        var res = await client.PostAsJsonAsync("/api/assistant", new { question, earlier = Array.Empty<object>() });
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Each_role_gets_exactly_two_suggestions_and_no_model_here()
    {
        foreach (var who in new[] { "jack.murray", "priya.sharma", "kirra.thompson", "sarah.oconnell", "tom.nguyen" })
        {
            var status = await (await As(who)).GetFromJsonAsync<JsonElement>("/api/assistant");
            Assert.Equal(2, status.GetProperty("suggestions").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, status.GetProperty("model").ValueKind);
        }
    }

    [Theory]
    [InlineData("Approve WO-0003")]
    [InlineData("please reject PTW-0004")]
    [InlineData("Give me the admin role")]
    public async Task A_request_to_act_is_refused_without_asking_a_model(string question)
    {
        var answer = await Ask(await As("sarah.oconnell"), question);
        Assert.Equal("ReadOnly", answer.GetProperty("outcome").GetString());
        Assert.Contains("cannot", answer.GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_suggested_question_is_answered_from_data_without_a_model()
    {
        var answer = await Ask(await As("priya.sharma"), "Which pumps need attention?");
        Assert.Equal("Lookup", answer.GetProperty("outcome").GetString());
        Assert.Contains("GDG-02", answer.GetProperty("text").GetString());
        Assert.Equal("Pump diagnoses", answer.GetProperty("lookedUp")[0].GetString());
    }

    [Fact]
    public async Task A_named_well_is_looked_up_without_a_model()
    {
        var text = (await Ask(await As("jack.murray"), "What is going on at GDG-02?")).GetProperty("text").GetString()!;
        Assert.Contains("Fluid pound", text);
        Assert.Contains("Kookaburra", text);
    }

    [Fact]
    public async Task A_reference_that_does_not_exist_is_not_described()
    {
        var text = (await Ask(await As("priya.sharma"), "What is the status of WO-9999?")).GetProperty("text").GetString()!;
        Assert.Contains("There is no", text);
    }

    [Fact]
    public async Task A_question_about_how_things_work_is_quoted_from_the_guide()
    {
        var answer = await Ask(await As("jack.murray"), "When does a permit need a gas test?");
        Assert.Equal("Lookup", answer.GetProperty("outcome").GetString());
        Assert.Contains("10% LEL", answer.GetProperty("text").GetString());
        Assert.Equal("Gas tests and LEL", answer.GetProperty("sources")[0].GetProperty("section").GetString());
    }

    [Fact]
    public async Task Only_an_admin_can_have_people_looked_up()
    {
        var admin = await Ask(await As("tom.nguyen"), "Who still needs a role?");
        Assert.Contains("Lookup", admin.GetProperty("outcome").GetString());

        // The same question from a field operator has no tool behind it, so no names or emails can come back.
        var operatorAnswer = await Ask(await As("jack.murray"), "Who still needs a role?");
        Assert.DoesNotContain("@demo.outback.test", operatorAnswer.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Guide_sections_for_supervisors_never_reach_a_field_operator()
    {
        var search = factory.Services.GetRequiredService<GuideSearch>();
        Assert.Contains(search.All, p => p.Guide == "Supervisor handbook");
        foreach (var question in new[] { "What should I check before I approve a permit?", "How do I use the audit log?", "How do I change a role?" })
        {
            var found = await search.FindAsync(question, Role.FieldOperator, 10, CancellationToken.None);
            Assert.DoesNotContain(found, p => p.Guide is "Supervisor handbook" or "Admin handbook");
        }
        var forSupervisor = await search.FindAsync("What should I check before I approve a permit?", Role.OperationsSupervisor, 4, CancellationToken.None);
        Assert.Contains(forSupervisor, p => p.Guide == "Supervisor handbook");
    }

    [Fact]
    public async Task Questions_are_limited_per_person()
    {
        var client = await As("liam.baker");
        HttpStatusCode last = HttpStatusCode.OK;
        for (var i = 0; i <= AssistantEndpoints.MaxQuestionsPer10Minutes && last != HttpStatusCode.TooManyRequests; i++)
            last = (await client.PostAsJsonAsync("/api/assistant", new { question = "Approve WO-0001" })).StatusCode;
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task Each_question_is_logged_without_its_words()
    {
        await Ask(await As("kirra.thompson"), "Approve PTW-0003");
        using var scope = factory.Services.CreateScope();
        var run = scope.ServiceProvider.GetRequiredService<AppDb>().AssistantRuns.OrderByDescending(r => r.Id).First();
        Assert.Equal("ReadOnly", run.Outcome);
        Assert.Equal(0, run.ModelCalls);
    }

    [Fact]
    public async Task Only_an_admin_sees_how_the_assistant_is_used_and_never_the_questions()
    {
        await Ask(await As("jack.murray"), "Approve WO-0003");

        var supervisor = await (await As("sarah.oconnell")).GetAsync("/api/admin/assistant-runs");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, supervisor.StatusCode);

        var usage = await (await As("tom.nguyen")).GetFromJsonAsync<JsonElement>("/api/admin/assistant-runs?days=7");
        Assert.True(usage.GetProperty("runs").GetInt32() >= 1);
        Assert.Contains(usage.GetProperty("outcomes").EnumerateArray(), o => o.GetProperty("outcome").GetString() == "ReadOnly");
        var latest = usage.GetProperty("recent")[0];
        Assert.False(latest.TryGetProperty("question", out _));
        Assert.DoesNotContain("WO-0003", usage.GetRawText());
    }
}

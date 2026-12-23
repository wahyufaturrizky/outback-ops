using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;

namespace Outback.Api.Features.Admin;

public record UserRow(Guid Id, string Name, string Email, string? Title, Role Role, string RoleLabel, bool Microsoft, DateTimeOffset CreatedAt, DateTimeOffset? LastSignInAt);
public record RoleInput(Role Role);
public record RoleOption(Role Role, string Label, IReadOnlyCollection<string> Permissions);
public record AuditRow(long Id, string EntityType, Guid EntityId, string Action, string? Note, string ActorName, DateTimeOffset At);

/// <summary>How the assistant has been used: cost, speed and outcome. Never the questions, which are not stored.</summary>
public record AssistantUsage(int Days, int Runs, long InputTokens, long OutputTokens, int MedianMs, int SlowestMs,
    AssistantOutcomeRow[] Outcomes, AssistantToolRow[] Tools, AssistantRunRow[] Recent);
public record AssistantOutcomeRow(string Outcome, int Runs, double ModelCalls, int InputTokens, int OutputTokens, int MedianMs, int SlowestMs);
public record AssistantToolRow(string Tool, int Calls);
public record AssistantRunRow(long Id, DateTimeOffset At, string Outcome, string? Model, string[] Tools, int ModelCalls, int InputTokens, int OutputTokens, int DurationMs);

public static class AdminEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin").WithTags("Admin");

        g.MapGet("/roles", () => Enum.GetValues<Role>().Select(r => new RoleOption(r, Permission.Label(r), Permission.For(r))))
            .RequireAuthorization(Permission.ViewOperations);

        g.MapGet("/users", async (AppDb db) =>
            (await db.Users.OrderBy(u => u.Role == Role.Viewer ? 0 : 1).ThenBy(u => u.Name).ToListAsync())
                .Select(u => new UserRow(u.Id, u.Name, u.Email, u.Title, u.Role, Permission.Label(u.Role), u.MicrosoftId != null, u.CreatedAt, u.LastSignInAt)))
            .RequireAuthorization(Permission.ManageUsers);

        g.MapPut("/users/{id:guid}/role", async (Guid id, RoleInput input, AppDb db, CurrentUser me) =>
        {
            if (!Enum.IsDefined(input.Role)) throw AppException.Invalid("Choose a role from the list.");
            if (id == me.Id) throw AppException.Forbidden("You cannot change your own role. Ask another admin.");
            var user = await db.Users.FindAsync(id) ?? throw AppException.NotFound("The user");
            if (user.Role == input.Role) throw AppException.Conflict($"{user.Name} is already a {Permission.Label(input.Role).ToLowerInvariant()}.");
            var admin = await me.GetAsync();
            db.Activities.Add(Workflow.Record("User", user.Id, "role changed",
                admin, $"{user.Name}: {Permission.Label(user.Role)} → {Permission.Label(input.Role)}"));
            user.Role = input.Role;
            await db.SaveChangesAsync();
            return new UserRow(user.Id, user.Name, user.Email, user.Title, user.Role, Permission.Label(user.Role), user.MicrosoftId != null, user.CreatedAt, user.LastSignInAt);
        }).RequireAuthorization(Permission.ManageUsers).ProducesProblem(404).ProducesProblem(409);

        g.MapGet("/audit", async (AppDb db, string? type) =>
        {
            var q = db.Activities.AsQueryable();
            if (!string.IsNullOrWhiteSpace(type)) q = q.Where(a => a.EntityType == type);
            return await q.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Take(200)
                .Select(a => new AuditRow(a.Id, a.EntityType, a.EntityId, a.Action, a.Note, a.ActorName, a.At)).ToListAsync();
        }).RequireAuthorization(Permission.ViewAudit);

        g.MapGet("/assistant-runs", async (AppDb db, int? days, CancellationToken ct) =>
        {
            var span = Math.Clamp(days ?? 7, 1, 90);
            var since = DateTimeOffset.UtcNow.AddDays(-span);
            var runs = await db.AssistantRuns.Where(r => r.At >= since).OrderByDescending(r => r.At).ThenByDescending(r => r.Id)
                .Take(5000).ToListAsync(ct);
            var tools = runs.Select(r => r.Tools.Split(',', StringSplitOptions.RemoveEmptyEntries)).ToList();
            return new AssistantUsage(
                span, runs.Count, runs.Sum(r => (long)r.InputTokens), runs.Sum(r => (long)r.OutputTokens),
                Median(runs.Select(r => r.DurationMs)), runs.Count == 0 ? 0 : runs.Max(r => r.DurationMs),
                runs.GroupBy(r => r.Outcome).OrderByDescending(o => o.Count()).Select(o => new AssistantOutcomeRow(
                    o.Key, o.Count(), Math.Round(o.Average(r => r.ModelCalls), 1), (int)Math.Round(o.Average(r => r.InputTokens)),
                    (int)Math.Round(o.Average(r => r.OutputTokens)), Median(o.Select(r => r.DurationMs)), o.Max(r => r.DurationMs))).ToArray(),
                tools.SelectMany(t => t).GroupBy(t => t).OrderByDescending(t => t.Count()).ThenBy(t => t.Key)
                    .Select(t => new AssistantToolRow(t.Key, t.Count())).ToArray(),
                runs.Take(20).Select((r, i) => new AssistantRunRow(r.Id, r.At, r.Outcome, r.Model, tools[i], r.ModelCalls, r.InputTokens, r.OutputTokens, r.DurationMs)).ToArray());
        }).RequireAuthorization(Permission.ManageUsers).ProducesProblem(400);
    }

    private static int Median(IEnumerable<int> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0) return 0;
        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}

using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;

namespace Outback.Api.Features.Admin;

public record UserRow(Guid Id, string Name, string Email, string? Title, Role Role, string RoleLabel, bool Microsoft, DateTimeOffset CreatedAt, DateTimeOffset? LastSignInAt);
public record RoleInput(Role Role);
public record RoleOption(Role Role, string Label, IReadOnlyCollection<string> Permissions);
public record AuditRow(long Id, string EntityType, Guid EntityId, string Action, string? Note, string ActorName, DateTimeOffset At);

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
        }).RequireAuthorization(Permission.ManageUsers);

        g.MapGet("/audit", async (AppDb db, string? type) =>
        {
            var q = db.Activities.AsQueryable();
            if (!string.IsNullOrWhiteSpace(type)) q = q.Where(a => a.EntityType == type);
            return await q.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Take(200)
                .Select(a => new AuditRow(a.Id, a.EntityType, a.EntityId, a.Action, a.Note, a.ActorName, a.At)).ToListAsync();
        }).RequireAuthorization(Permission.ViewAudit);
    }
}

using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;

namespace Outback.Api.Features.Auth;

public record LoginInput(string Email, string Password);
public record RegisterInput(string Name, string Email, string Password);
public record MicrosoftInput(string IdToken);
public record UserView(Guid Id, string Name, string Email, string? Title, Role Role, string RoleLabel, IReadOnlyCollection<string> Permissions, bool Microsoft);
public record SessionView(string Token, DateTimeOffset ExpiresAt, UserView User);
public record AuthConfigView(bool MicrosoftEnabled, string? MicrosoftClientId, string? MicrosoftTenant);

public static class AuthEndpoints
{
    public static UserView View(User u) =>
        new(u.Id, u.Name, u.Email, u.Title, u.Role, Permission.Label(u.Role), Permission.For(u.Role), u.MicrosoftId is not null);

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth").WithTags("Auth");

        g.MapGet("/config", (MicrosoftOptions ms) =>
            new AuthConfigView(ms.Enabled, ms.Enabled ? ms.ClientId : null, ms.Enabled ? ms.Tenant : null));

        g.MapPost("/login", async (LoginInput input, AppDb db, IPasswordHasher<User> hasher, TokenIssuer tokens) =>
        {
            var email = input.Email?.Trim().ToLowerInvariant() ?? "";
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            // The same message for an unknown email and a wrong password, so the form does not reveal who has an account.
            const string wrong = "That email and password do not match an account.";
            if (user?.PasswordHash is null) throw new AppException(401, user is null ? wrong : "This account signs in with Microsoft.");
            var check = hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password ?? "");
            if (check == PasswordVerificationResult.Failed) throw new AppException(401, wrong);
            if (check == PasswordVerificationResult.SuccessRehashNeeded) user.PasswordHash = hasher.HashPassword(user, input.Password!);
            return await StartSession(user, db, tokens);
        }).ProducesProblem(401);

        g.MapPost("/register", async (RegisterInput input, AppDb db, IPasswordHasher<User> hasher, TokenIssuer tokens) =>
        {
            var email = input.Email?.Trim().ToLowerInvariant() ?? "";
            var name = input.Name?.Trim() ?? "";
            if (name.Length is < 2 or > 120) throw AppException.Invalid("Enter your full name.");
            if (!MailAddress.TryCreate(email, out _)) throw AppException.Invalid("Enter a valid email address.");
            if ((input.Password ?? "").Length < 8) throw AppException.Invalid("Use a password of at least 8 characters.");
            if (await db.Users.AnyAsync(u => u.Email == email)) throw AppException.Conflict("An account with this email already exists. Sign in instead.");

            // New accounts can look but not act. An admin gives them a working role.
            var user = new User { Email = email, Name = name, Role = Role.Viewer, Title = "New member" };
            user.PasswordHash = hasher.HashPassword(user, input.Password!);
            db.Users.Add(user);
            db.Activities.Add(Workflow.Record("User", user.Id, "registered", user, null));
            return await StartSession(user, db, tokens);
        }).ProducesProblem(409);

        g.MapPost("/microsoft", async (MicrosoftInput input, AppDb db, MicrosoftTokenValidator validator, TokenIssuer tokens, CancellationToken ct) =>
        {
            var who = await validator.ValidateAsync(input.IdToken, ct);
            var user = await db.Users.FirstOrDefaultAsync(u => u.MicrosoftId == who.MicrosoftId, ct);
            if (user is null)
            {
                // Never link to an existing password account by email alone: some Microsoft tenants let people set any email.
                if (await db.Users.AnyAsync(u => u.Email == who.Email, ct))
                    throw AppException.Conflict("An account with this email already exists. Sign in with your password.");
                user = new User { Email = who.Email, Name = who.Name, MicrosoftId = who.MicrosoftId, Role = Role.Viewer, Title = "New member" };
                db.Users.Add(user);
                db.Activities.Add(Workflow.Record("User", user.Id, "registered with Microsoft", user, null));
            }
            return await StartSession(user, db, tokens);
        }).ProducesProblem(401).ProducesProblem(409);

        g.MapGet("/me", async (CurrentUser me) => View(await me.GetAsync())).RequireAuthorization();
    }

    private static async Task<SessionView> StartSession(User user, AppDb db, TokenIssuer tokens)
    {
        user.LastSignInAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        var (token, expires) = tokens.Issue(user);
        return new SessionView(token, expires, View(user));
    }
}

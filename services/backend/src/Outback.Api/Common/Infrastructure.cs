using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Outback.Api.Data;

namespace Outback.Api.Common;

/// <summary>A rule was broken. Becomes a problem-details response with this status and message.</summary>
public class AppException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
    public static AppException NotFound(string what) => new(404, $"{what} was not found.");
    public static AppException Conflict(string message) => new(409, message);
    public static AppException Forbidden(string message) => new(403, message);
    public static AppException Invalid(string message) => new(400, message);
}

public class ProblemHandler(IProblemDetailsService problems, ILogger<ProblemHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken ct)
    {
        var (status, title, detail) = error switch
        {
            AppException e => (e.Status, Title(e.Status), e.Message),
            DbUpdateConcurrencyException => (409, "Conflict", "Someone else changed this record a moment ago. Reload it and try again."),
            BadHttpRequestException e => (400, "Bad request", e.Message),
            _ => (500, "Server error", "Something went wrong on our side. Try again in a moment."),
        };
        if (status == 500) log.LogError(error, "Unhandled error on {Path}", http.Request.Path);
        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new()
        {
            HttpContext = http,
            Exception = error,
            ProblemDetails = { Status = status, Title = title, Detail = detail },
        });
    }

    private static string Title(int status) => status switch
    {
        400 => "Bad request", 401 => "Not signed in", 403 => "Not allowed", 404 => "Not found", 409 => "Conflict", _ => "Error",
    };
}

/// <summary>
/// Reads the person's role from the database on each request, so a change by an admin applies at once
/// and not only after the next sign-in.
/// </summary>
public class RoleFromDatabase(AppDb db) : IClaimsTransformation
{
    public const string RoleClaim = "outback_role";

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(c => c.Type == RoleClaim)) return principal;
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var id)) return principal;
        var role = await db.Users.Where(u => u.Id == id).Select(u => (Role?)u.Role).FirstOrDefaultAsync();
        if (role is null) return principal;
        var copy = principal.Clone();
        ((ClaimsIdentity)copy.Identity!).AddClaim(new Claim(RoleClaim, role.Value.ToString()));
        return copy;
    }
}

/// <summary>The signed-in person for this request.</summary>
public class CurrentUser(IHttpContextAccessor http, AppDb db)
{
    private User? _user;

    public Guid Id => Guid.Parse(Principal.FindFirstValue("sub") ?? throw new AppException(401, "Sign in first."));
    public Role Role => Enum.Parse<Role>(Principal.FindFirstValue(RoleFromDatabase.RoleClaim) ?? nameof(Role.Viewer));
    public bool Can(string permission) => Permission.Has(Role, permission);

    public async Task<User> GetAsync() =>
        _user ??= await db.Users.FindAsync(Id) ?? throw new AppException(401, "Your account no longer exists.");

    private ClaimsPrincipal Principal => http.HttpContext?.User ?? throw new InvalidOperationException("No request.");
}

public static class Database
{
    /// <summary>
    /// Accepts both a key-value connection string and the postgresql:// URL that Neon and other hosts hand out.
    /// </summary>
    public static string ConnectionString(IConfiguration config)
    {
        var raw = config["DATABASE_URL"] ?? config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Default or DATABASE_URL.");
        return FromUrl(raw);
    }

    public static string FromUrl(string raw)
    {
        if (!raw.StartsWith("postgres://") && !raw.StartsWith("postgresql://")) return raw;
        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = uri.AbsolutePath.Trim('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
        };
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        b.SslMode = query["sslmode"] switch
        {
            "disable" => SslMode.Disable,
            "prefer" => SslMode.Prefer,
            "verify-full" => SslMode.VerifyFull,
            null when uri.Host is "localhost" or "127.0.0.1" => SslMode.Disable,
            _ => SslMode.Require,
        };
        return b.ConnectionString;
    }
}

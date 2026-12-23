using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Outback.Api.Common;
using Outback.Api.Data;
using Outback.Api.Features.Admin;
using Outback.Api.Features.Assistant;
using Outback.Api.Features.Auth;
using Outback.Api.Features.Emissions;
using Outback.Api.Features.Hse;
using Outback.Api.Features.Permits;
using Outback.Api.Features.Telemetry;
using Outback.Api.Features.Wells;
using Outback.Api.Features.WorkOrders;

var builder = WebApplication.CreateBuilder(args);

// The host tells the container which port to listen on.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemHandler>();
builder.Services.AddApiContract();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<AppDb>(o => o.UseNpgsql(Database.ConnectionString(builder.Configuration)));

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
var microsoft = builder.Configuration.GetSection("Microsoft").Get<MicrosoftOptions>() ?? new MicrosoftOptions();
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton(microsoft);
builder.Services.AddSingleton<TokenIssuer>();
builder.Services.AddSingleton<MicrosoftTokenValidator>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<IClaimsTransformation, RoleFromDatabase>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Issuer,
        IssuerSigningKey = jwt.SigningKey(),
        NameClaimType = "name",
        ClockSkew = TimeSpan.FromMinutes(1),
    };
    // Browsers cannot set headers on a WebSocket, so SignalR sends the token in the query string.
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (ctx.HttpContext.Request.Path.StartsWithSegments("/hubs")) ctx.Token = ctx.Request.Query["access_token"];
            return Task.CompletedTask;
        },
    };
});
builder.Services.AddAuthorization(o =>
{
    foreach (var permission in Permission.All)
        o.AddPolicy(permission, p => p.RequireAuthenticatedUser().RequireAssertion(ctx =>
            Enum.TryParse<Role>(ctx.User.FindFirst(RoleFromDatabase.RoleClaim)?.Value, out var role) && Permission.Has(role, permission)));
});

var origins = (builder.Configuration["Cors:Origins"] ?? "http://localhost:5173")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

builder.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<TelemetryState>();
if (builder.Configuration.GetValue("Telemetry:Enabled", true)) builder.Services.AddHostedService<TelemetrySimulator>();

// The assistant: guides and read-only tools always, a language model when one is reachable.
builder.Services.AddSingleton(builder.Configuration.GetSection("Assistant").Get<AssistantSettings>() ?? new AssistantSettings());
builder.Services.AddHttpClient(ModelGateway.Client, c => c.Timeout = TimeSpan.FromSeconds(60))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(2) });
builder.Services.AddHttpClient(ModelGateway.QuickClient, c => c.Timeout = TimeSpan.FromSeconds(5))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(2) });
builder.Services.AddSingleton<ModelGateway>();
builder.Services.AddSingleton<GuideSearch>();
builder.Services.AddScoped<AssistantTools>();
builder.Services.AddScoped<Assistant>();
builder.Services.AddRateLimiter(o =>
{
    o.AddPolicy(AssistantEndpoints.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst("sub")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = AssistantEndpoints.MaxQuestionsPer10Minutes, Window = TimeSpan.FromMinutes(10) }));
    o.OnRejected = (ctx, ct) => new ValueTask(Results.Problem(statusCode: 429, title: "Too many requests",
        detail: "That is a lot of questions. Try again in a few minutes.").ExecuteAsync(ctx.HttpContext));
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi();
app.MapOpenApi("/openapi/{documentName}.yaml");
var api = app.MapGroup("").WithCommonRefusals();
api.MapGet("/api/health", async (AppDb db) => new { status = "ok", database = await db.Database.CanConnectAsync() ? "ok" : "down" })
    .WithTags("Health");
AuthEndpoints.Map(api);
OperationsEndpoints.Map(api);
WorkOrderEndpoints.Map(api);
PermitEndpoints.Map(api);
HseEndpoints.Map(api);
EmissionsEndpoints.Map(api);
AdminEndpoints.Map(api);
AssistantEndpoints.Map(api);
app.MapHub<TelemetryHub>("/hubs/telemetry");

if (app.Configuration.GetValue("Database:MigrateOnStart", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue("Database:Seed", true))
        await Seed.RunAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), app.Logger);
}

app.Run();

/// <summary>Lets the tests start the app in memory.</summary>
public partial class Program;

using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Outback.Api.Common;
using Outback.Api.Data;

namespace Outback.Api.Features.Auth;

public class JwtOptions
{
    public string Issuer { get; set; } = "outback-ops";
    public string Key { get; set; } = "";
    public int Hours { get; set; } = 12;

    public SymmetricSecurityKey SigningKey()
    {
        if (Encoding.UTF8.GetByteCount(Key) < 32)
            throw new InvalidOperationException("Jwt:Key must be at least 32 bytes. Set it with the Jwt__Key environment variable.");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key));
    }
}

public class TokenIssuer(JwtOptions options)
{
    /// <summary>Signs a session token. The role is not in it: it is read from the database on every request.</summary>
    public (string Token, DateTimeOffset Expires) Issue(User user)
    {
        var expires = DateTimeOffset.UtcNow.AddHours(options.Hours);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Issuer,
            Expires = expires.UtcDateTime,
            Subject = new ClaimsIdentity([
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Name, user.Name),
            ]),
            SigningCredentials = new SigningCredentials(options.SigningKey(), SecurityAlgorithms.HmacSha256),
        });
        return (token, expires);
    }
}

public class MicrosoftOptions
{
    /// <summary>Application (client) id of the Entra app registration. Microsoft sign-in is off when empty.</summary>
    public string ClientId { get; set; } = "";
    /// <summary>"common" for any work, school or personal account, "organizations" for work accounts only, or one tenant id.</summary>
    public string Tenant { get; set; } = "common";
    public bool Enabled => !string.IsNullOrWhiteSpace(ClientId);
}

public record MicrosoftIdentity(string MicrosoftId, string Email, string Name);

/// <summary>
/// Checks an ID token that the browser got from Microsoft: signed by Microsoft, issued for this app, not expired.
/// It proves who the person is. What they may do is decided by the role in our own database.
/// </summary>
public class MicrosoftTokenValidator(MicrosoftOptions options)
{
    private readonly ConfigurationManager<OpenIdConnectConfiguration> _config = new(
        "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration",
        new OpenIdConnectConfigurationRetriever(),
        new HttpDocumentRetriever());

    public async Task<MicrosoftIdentity> ValidateAsync(string idToken, CancellationToken ct)
    {
        if (!options.Enabled) throw AppException.Invalid("Microsoft sign-in is not set up on this server.");
        var config = await _config.GetConfigurationAsync(ct);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidAudience = options.ClientId,
            IssuerSigningKeys = config.SigningKeys,
            // Each tenant has its own issuer, so "common" cannot list them. Check that the issuer matches the token's own tenant.
            IssuerValidator = (issuer, token, _) =>
            {
                var tid = ((JsonWebToken)token).TryGetClaim("tid", out var c) ? c.Value : "";
                // Personal Microsoft accounts all share one tenant ID. "organizations" means work and school accounts only.
                const string personal = "9188040d-6c67-4c5b-b112-36a304b66dad";
                var tenantAllowed = options.Tenant switch
                {
                    "common" => true,
                    "organizations" => tid != personal,
                    "consumers" => tid == personal,
                    _ => options.Tenant == tid,
                };
                if (tenantAllowed && issuer == $"https://login.microsoftonline.com/{tid}/v2.0") return issuer;
                throw new SecurityTokenInvalidIssuerException("This Microsoft account's organisation is not allowed.");
            },
        });
        if (!result.IsValid) throw new AppException(401, "Microsoft could not confirm who you are. Try signing in again.");

        string Claim(string type) => result.Claims.TryGetValue(type, out var v) ? v?.ToString() ?? "" : "";
        var email = Claim("email") is { Length: > 0 } e ? e : Claim("preferred_username");
        if (string.IsNullOrWhiteSpace(email)) throw AppException.Invalid("Your Microsoft account did not share an email address.");
        return new MicrosoftIdentity($"{Claim("tid")}:{Claim("oid")}", email.ToLowerInvariant(), Claim("name") is { Length: > 0 } n ? n : email);
    }
}

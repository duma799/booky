using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Booky.Api.Auth;

public sealed record IssuedToken(string AccessToken, int ExpiresInSeconds);

public sealed class JwtTokenService(IOptions<JwtOptions> options)
{
    private readonly JsonWebTokenHandler _handler = new();

    public IssuedToken Create(IdentityUser user, IEnumerable<string> roles, int? storeId = null)
    {
        var jwt = options.Value;
        var now = DateTime.UtcNow;
        var lifetime = TimeSpan.FromMinutes(jwt.LifetimeMinutes);

        var claims = new List<Claim>
        {
            new(BookyClaims.UserId, user.Id),
            new(BookyClaims.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };
        claims.AddRange(roles.Select(role => new Claim(BookyClaims.Role, role)));
        if (storeId is not null)
        {
            claims.Add(new Claim(BookyClaims.StoreId, storeId.Value.ToString(), ClaimValueTypes.Integer32));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            SigningCredentials = new SigningCredentials(CreateSigningKey(jwt), SecurityAlgorithms.HmacSha256)
        };

        return new IssuedToken(_handler.CreateToken(descriptor), (int)lifetime.TotalSeconds);
    }

    public static SymmetricSecurityKey CreateSigningKey(JwtOptions jwt) => new(Encoding.UTF8.GetBytes(jwt.SigningKey));
}

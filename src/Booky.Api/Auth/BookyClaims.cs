using Microsoft.IdentityModel.JsonWebTokens;

namespace Booky.Api.Auth;

public static class BookyClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Role = "role";
    public const string StoreId = "store_id";
}

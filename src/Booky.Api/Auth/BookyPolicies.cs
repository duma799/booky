using Microsoft.AspNetCore.Authorization;

namespace Booky.Api.Auth;

public static class BookyPolicies
{
    public const string CatalogRead = nameof(CatalogRead);
    public const string CatalogWrite = nameof(CatalogWrite);
    public const string Sell = nameof(Sell);
    public const string Reports = nameof(Reports);

    public static AuthorizationBuilder AddBookyPolicies(this AuthorizationBuilder builder) => builder
        .AddPolicy(CatalogRead, policy => policy.RequireRole(BookyRoles.Viewer, BookyRoles.Seller, BookyRoles.SuperUser))
        .AddPolicy(CatalogWrite, policy => policy.RequireRole(BookyRoles.SuperUser))
        .AddPolicy(Sell, policy => policy.RequireRole(BookyRoles.Seller))
        .AddPolicy(Reports, policy => policy.RequireRole(BookyRoles.SuperUser, BookyRoles.Seller));
}

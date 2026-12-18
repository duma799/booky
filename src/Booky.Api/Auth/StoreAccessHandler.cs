using Microsoft.AspNetCore.Authorization;

namespace Booky.Api.Auth;

public sealed class StoreAccessHandler : AuthorizationHandler<StoreAccessRequirement, int>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, StoreAccessRequirement requirement, int storeId)
    {
        if (context.User.IsInRole(BookyRoles.SuperUser))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var storeClaim = context.User.FindFirst(BookyClaims.StoreId)?.Value;
        if (context.User.IsInRole(BookyRoles.Seller)
            && int.TryParse(storeClaim, out var userStoreId)
            && userStoreId == storeId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

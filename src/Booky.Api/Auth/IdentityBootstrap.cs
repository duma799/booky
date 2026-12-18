using Booky.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Booky.Api.Auth;

internal static class IdentityBootstrap
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        await using var scope = services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { BookyRoles.Viewer, BookyRoles.Seller, BookyRoles.SuperUser })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)));
            }
        }

        var email = configuration["BookyAdmin:Email"];
        var password = configuration["BookyAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Set both BookyAdmin:Email and BookyAdmin:Password to create the initial admin.");
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
        {
            if (!await userManager.IsInRoleAsync(user, BookyRoles.SuperUser))
            {
                throw new InvalidOperationException("The initial admin email belongs to an existing account without the SuperUser role. Choose a different email.");
            }

            return;
        }

        var dbContext = scope.ServiceProvider.GetRequiredService<BookyDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        user = new IdentityUser { UserName = email, Email = email };
        EnsureSucceeded(await userManager.CreateAsync(user, password));
        EnsureSucceeded(await userManager.AddToRoleAsync(user, BookyRoles.SuperUser));
        await transaction.CommitAsync();
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Could not initialize Booky identity: {errors}.");
        }
    }
}

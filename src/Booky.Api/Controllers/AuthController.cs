using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.DTO.Auth;
using Booky.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth")]
public sealed class AuthController(
    BookyDbContext dbContext,
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    JwtTokenService tokenService,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(CredentialsRequest request)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        var user = new IdentityUser { UserName = request.Email, Email = request.Email };
        var result = await userManager.CreateAsync(user, request.Password);

        if (result.Errors.Any(error => error.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
            or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            throw new ConflictException("An account with this email already exists.");
        }

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Code, error.Description);
            }

            return ValidationProblem(ModelState);
        }

        var assigned = await userManager.AddToRoleAsync(user, BookyRoles.Viewer);
        if (!assigned.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not assign the Viewer role: {string.Join(", ", assigned.Errors.Select(error => error.Code))}.");
        }

        await transaction.CommitAsync(HttpContext.RequestAborted);
        logger.LogInformation("User {UserId} registered with the {Role} role", user.Id, BookyRoles.Viewer);
        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(CredentialsRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            logger.LogWarning("Failed login attempt for user {Email}", request.Email);
            throw new UnauthorizedException("Invalid email or password.");
        }

        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            logger.LogWarning("Login attempt for locked out user {UserId}", user.Id);
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!result.Succeeded)
        {
            logger.LogWarning("Failed login attempt for user {Email}", request.Email);
            throw new UnauthorizedException("Invalid email or password.");
        }

        var roles = await userManager.GetRolesAsync(user);
        int? storeId = null;
        if (roles.Contains(BookyRoles.Seller))
        {
            var seller = await dbContext.Sellers.SingleOrDefaultAsync(seller => seller.UserId == user.Id);
            if (seller is not { IsActive: true })
            {
                logger.LogWarning("Login attempt for inactive seller {UserId}", user.Id);
                throw new UnauthorizedException("Invalid email or password.");
            }

            storeId = seller.StoreId;
        }

        var token = tokenService.Create(user, roles, storeId);
        return Ok(new LoginResponse(token.AccessToken, "Bearer", token.ExpiresInSeconds));
    }
}

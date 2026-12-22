using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.DTO.Sellers;
using Booky.Api.Entities;
using Booky.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogWrite)]
[Route("api/sellers")]
public sealed class SellersController(
    BookyDbContext dbContext,
    UserManager<IdentityUser> userManager,
    ILogger<SellersController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateSellerRequest request)
    {
        if (!await dbContext.Stores.AnyAsync(store => store.Id == request.StoreId))
        {
            ModelState.AddModelError(nameof(request.StoreId), "The store does not exist.");
            return ValidationProblem(ModelState);
        }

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

        var assigned = await userManager.AddToRoleAsync(user, BookyRoles.Seller);
        if (!assigned.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not assign the Seller role: {string.Join(", ", assigned.Errors.Select(error => error.Code))}.");
        }

        var seller = new Seller
        {
            UserId = user.Id,
            StoreId = request.StoreId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            HiredAt = DateTime.UtcNow
        };
        dbContext.Sellers.Add(seller);
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);

        logger.LogInformation("Seller {SellerId} created for store {StoreId} by {UserName}",
            seller.Id, seller.StoreId, User.Identity?.Name);

        var response = new SellerResponse(seller.Id, request.Email, seller.FirstName, seller.LastName,
            seller.StoreId, seller.IsActive, seller.HiredAt);
        return CreatedAtAction(nameof(GetById), new { id = seller.Id }, response);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var sellers = await dbContext.Sellers
            .OrderBy(seller => seller.Id)
            .Select(seller => new SellerResponse(seller.Id, seller.User.Email!, seller.FirstName, seller.LastName,
                seller.StoreId, seller.IsActive, seller.HiredAt))
            .ToListAsync();

        return Ok(sellers);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var seller = await dbContext.Sellers
            .Where(seller => seller.Id == id)
            .Select(seller => new SellerResponse(seller.Id, seller.User.Email!, seller.FirstName, seller.LastName,
                seller.StoreId, seller.IsActive, seller.HiredAt))
            .SingleOrDefaultAsync();
        if (seller is null)
        {
            throw new NotFoundException($"Seller with ID {id} not found.");
        }

        return Ok(seller);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateSellerRequest request)
    {
        var seller = await dbContext.Sellers.FindAsync(id);
        if (seller is null)
        {
            throw new NotFoundException($"Seller with ID {id} not found.");
        }

        if (!await dbContext.Stores.AnyAsync(store => store.Id == request.StoreId))
        {
            ModelState.AddModelError(nameof(request.StoreId), "The store does not exist.");
            return ValidationProblem(ModelState);
        }

        seller.FirstName = request.FirstName;
        seller.LastName = request.LastName;
        seller.StoreId = request.StoreId;
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Seller {SellerId} updated by {UserName}", id, User.Identity?.Name);

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var seller = await dbContext.Sellers.FindAsync(id);
        if (seller is null)
        {
            throw new NotFoundException($"Seller with ID {id} not found.");
        }

        seller.IsActive = false;
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Seller {SellerId} deactivated by {UserName}", id, User.Identity?.Name);

        return NoContent();
    }
}

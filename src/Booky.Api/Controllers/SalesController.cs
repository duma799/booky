using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.DTO.Sales;
using Booky.Api.Entities;
using Booky.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Route("api/sales")]
public sealed class SalesController(
    BookyDbContext dbContext,
    IAuthorizationService authorizationService,
    ILogger<SalesController> logger) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = BookyPolicies.Sell)]
    public async Task<IActionResult> Create(CreateSaleRequest request)
    {
        var userId = User.FindFirst(BookyClaims.UserId)?.Value;
        var seller = await dbContext.Sellers.SingleOrDefaultAsync(seller => seller.UserId == userId);
        if (seller is not { IsActive: true })
        {
            logger.LogWarning("Sale attempt by inactive or unknown seller {UserId}", userId);
            return Forbid();
        }

        var bookPrice = await dbContext.BookPrices.FindAsync(request.BookId, seller.StoreId);
        if (bookPrice is null)
        {
            if (!await dbContext.Books.AnyAsync(book => book.Id == request.BookId))
            {
                ModelState.AddModelError(nameof(request.BookId), "The book does not exist.");
                return ValidationProblem(ModelState);
            }

            throw new BusinessRuleException(
                $"Book {request.BookId} has no price in store {seller.StoreId}, so it cannot be sold there.");
        }

        var sale = new Sale
        {
            SellerId = seller.Id,
            StoreId = seller.StoreId,
            BookId = request.BookId,
            Quantity = request.Quantity,
            UnitPrice = bookPrice.Price,
            SoldAt = DateTime.UtcNow
        };
        dbContext.Sales.Add(sale);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Sale {SaleId}: seller {SellerId} sold {Quantity} of book {BookId} in store {StoreId}",
            sale.Id, sale.SellerId, sale.Quantity, sale.BookId, sale.StoreId);

        return CreatedAtAction(nameof(GetById), new { id = sale.Id }, ToResponse(sale));
    }

    [HttpGet]
    [Authorize(Policy = BookyPolicies.Reports)]
    public async Task<IActionResult> GetAll(DateOnly? from, DateOnly? to, int? storeId)
    {
        if (from > to)
        {
            ModelState.AddModelError(nameof(from), "'from' must be on or before 'to'.");
            return ValidationProblem(ModelState);
        }

        if (storeId is null && !User.IsInRole(BookyRoles.SuperUser)
            && int.TryParse(User.FindFirst(BookyClaims.StoreId)?.Value, out var ownStoreId))
        {
            storeId = ownStoreId;
        }

        if (storeId is null)
        {
            if (!User.IsInRole(BookyRoles.SuperUser))
            {
                return Forbid();
            }
        }
        else if (!await CanAccessStoreAsync(storeId.Value))
        {
            return Forbid();
        }

        var sales = dbContext.Sales.AsQueryable();
        if (storeId is not null)
        {
            sales = sales.Where(sale => sale.StoreId == storeId);
        }

        if (from is not null)
        {
            var start = from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            sales = sales.Where(sale => sale.SoldAt >= start);
        }

        if (to is not null)
        {
            var end = to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            sales = sales.Where(sale => sale.SoldAt < end);
        }

        var response = await sales
            .OrderByDescending(sale => sale.SoldAt)
            .Select(sale => new SaleResponse(sale.Id, sale.SellerId, sale.StoreId, sale.BookId, sale.Quantity,
                sale.UnitPrice, Math.Round(sale.Quantity * sale.UnitPrice, 2), sale.SoldAt))
            .ToListAsync();

        return Ok(response);
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = BookyPolicies.Reports)]
    public async Task<IActionResult> GetById(int id)
    {
        var sale = await dbContext.Sales.FindAsync(id);
        if (sale is null)
        {
            throw new NotFoundException($"Sale with ID {id} not found.");
        }

        if (!await CanAccessStoreAsync(sale.StoreId))
        {
            return Forbid();
        }

        return Ok(ToResponse(sale));
    }

    private async Task<bool> CanAccessStoreAsync(int storeId)
    {
        var result = await authorizationService.AuthorizeAsync(User, storeId, new StoreAccessRequirement());
        return result.Succeeded;
    }

    private static SaleResponse ToResponse(Sale sale) => new(
        sale.Id, sale.SellerId, sale.StoreId, sale.BookId, sale.Quantity,
        sale.UnitPrice, sale.Quantity * sale.UnitPrice, sale.SoldAt);
}

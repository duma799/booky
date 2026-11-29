using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.DTO.BookPrices;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Roles = BookyRoles.CatalogReaders)]
[Route("api/book-prices")]
public sealed class BookPricesController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public BookPricesController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{bookId:int}/{storeId:int}")]
    public async Task<IActionResult> GetById(int bookId, int storeId)
    {
        var bookPrice = await _dbContext.BookPrices.FindAsync(bookId, storeId);
        if (bookPrice is null)
        {
            return NotFound();
        }

        return Ok(new BookPriceResponse(bookPrice.BookId, bookPrice.StoreId, bookPrice.Price));
    }

    [HttpPost]
    [Authorize(Roles = BookyRoles.SuperUser)]
    public async Task<IActionResult> Create(CreateBookPriceRequest request)
    {
        if (!await _dbContext.Books.AnyAsync(book => book.Id == request.BookId))
        {
            ModelState.AddModelError(nameof(request.BookId), "The book does not exist.");
        }

        if (!await _dbContext.Stores.AnyAsync(store => store.Id == request.StoreId))
        {
            ModelState.AddModelError(nameof(request.StoreId), "The store does not exist.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var bookPrice = new BookPrice
        {
            BookId = request.BookId,
            StoreId = request.StoreId,
            Price = request.Price
        };
        _dbContext.BookPrices.Add(bookPrice);
        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException e)
        when (e.InnerException is PostgresException postgresError
              && postgresError.SqlState == PostgresErrorCodes.UniqueViolation
              && postgresError.ConstraintName == "PK_BookPrices")
        {
            return Conflict("A price already exists for this book in this store.");
        }

        var response = new BookPriceResponse(bookPrice.BookId, bookPrice.StoreId, bookPrice.Price);
        return CreatedAtAction(nameof(GetById), new { bookId = bookPrice.BookId, storeId = bookPrice.StoreId }, response);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var prices = await _dbContext.BookPrices
            .Select(bookPrice => new BookPriceResponse(bookPrice.BookId, bookPrice.StoreId, bookPrice.Price))
            .ToListAsync();

        return Ok(prices);
    }

    [HttpPut("{bookId:int}/{storeId:int}")]
    [Authorize(Roles = BookyRoles.SuperUser)]
    public async Task<IActionResult> Update(int bookId, int storeId, UpdateBookPriceRequest request)
    {
        var bookPrice = await _dbContext.BookPrices.FindAsync(bookId, storeId);
        if (bookPrice is null)
        {
            return NotFound();
        }

        bookPrice.Price = request.Price;
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{bookId:int}/{storeId:int}")]
    [Authorize(Roles = BookyRoles.SuperUser)]
    public async Task<IActionResult> Delete(int bookId, int storeId)
    {
        var bookPrice = await _dbContext.BookPrices.FindAsync(bookId, storeId);
        if (bookPrice is null)
        {
            return NotFound();
        }

        _dbContext.BookPrices.Remove(bookPrice);
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

}

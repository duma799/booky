using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.DTO.BookPrices;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[Route("api/book-prices")]
public sealed class BookPricesController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public BookPricesController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{bookId:int}/{storeId:int}")]
    [ProducesResponseType<BookPriceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetById(int bookId, int storeId)
    {
        var bookPrice = await _dbContext.BookPrices.FindAsync(bookId, storeId);
        if (bookPrice is null)
        {
            throw new NotFoundException($"Price for book {bookId} in store {storeId} not found.");
        }

        return Ok(new BookPriceResponse(bookPrice.BookId, bookPrice.StoreId, bookPrice.Price));
    }

    [HttpPost]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType<BookPriceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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
        await _dbContext.SaveChangesAsync();

        var response = new BookPriceResponse(bookPrice.BookId, bookPrice.StoreId, bookPrice.Price);
        return CreatedAtAction(nameof(GetById), new { bookId = bookPrice.BookId, storeId = bookPrice.StoreId }, response);
    }

    [HttpGet]
    [ProducesResponseType<List<BookPriceResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var prices = await _dbContext.BookPrices
            .Select(bookPrice => new BookPriceResponse(bookPrice.BookId, bookPrice.StoreId, bookPrice.Price))
            .ToListAsync();

        return Ok(prices);
    }

    [HttpPut("{bookId:int}/{storeId:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Update(int bookId, int storeId, UpdateBookPriceRequest request)
    {
        var bookPrice = await _dbContext.BookPrices.FindAsync(bookId, storeId);
        if (bookPrice is null)
        {
            throw new NotFoundException($"Price for book {bookId} in store {storeId} not found.");
        }

        bookPrice.Price = request.Price;
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{bookId:int}/{storeId:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(int bookId, int storeId)
    {
        var bookPrice = await _dbContext.BookPrices.FindAsync(bookId, storeId);
        if (bookPrice is null)
        {
            throw new NotFoundException($"Price for book {bookId} in store {storeId} not found.");
        }

        _dbContext.BookPrices.Remove(bookPrice);
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

}

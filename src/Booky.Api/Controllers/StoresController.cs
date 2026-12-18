using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.DTO.Stores;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[Route("api/stores")]
public sealed class StoresController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public StoresController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<StoreResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetById(int id)
    {
        var store = await _dbContext.Stores.FindAsync(id);
        if (store is null)
        {
            throw new NotFoundException($"Store with ID {id} not found.");
        }

        return Ok(new StoreResponse(store.Id, store.Name, store.Address));
    }

    [HttpGet("{id:int}/books")]
    [ProducesResponseType<List<StoreBookResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetBooks(int id)
    {
        if (!await _dbContext.Stores.AnyAsync(store => store.Id == id))
        {
            throw new NotFoundException($"Store with ID {id} not found.");
        }

        var books = await _dbContext.BookPrices
            .Where(bookPrice => bookPrice.StoreId == id)
            .Select(bookPrice => new StoreBookResponse(
                bookPrice.BookId, bookPrice.Book.Title, bookPrice.Book.ISBN, bookPrice.Price))
            .ToListAsync();

        return Ok(books);
    }

    [HttpPost]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType<StoreResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<IActionResult> Create(CreateStoreRequest request)
    {
        var store = new Store
        {
            Name = request.Name,
            Address = request.Address
        };
        _dbContext.Stores.Add(store);
        await _dbContext.SaveChangesAsync();

        var response = new StoreResponse(store.Id, store.Name, store.Address);
        return CreatedAtAction(nameof(GetById), new { id = store.Id }, response);
    }

    [HttpGet]
    [ProducesResponseType<List<StoreResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var stores = await _dbContext.Stores
            .Select(store => new StoreResponse(store.Id, store.Name, store.Address))
            .ToListAsync();

        return Ok(stores);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Update(int id, UpdateStoreRequest request)
    {
        var store = await _dbContext.Stores.FindAsync(id);
        if (store is null)
        {
            throw new NotFoundException($"Store with ID {id} not found.");
        }

        store.Name = request.Name;
        store.Address = request.Address;
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(int id)
    {
        var store = await _dbContext.Stores.FindAsync(id);
        if (store is null)
        {
            throw new NotFoundException($"Store with ID {id} not found.");
        }

        _dbContext.Stores.Remove(store);
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }
}

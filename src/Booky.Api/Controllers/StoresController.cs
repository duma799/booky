using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.DTO.Common;
using Booky.Api.Paging;
using Booky.Api.DTO.Stores;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[Route("api/stores")]
public sealed class StoresController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public StoresController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{id:int}")]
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
    public async Task<IActionResult> GetAll([FromQuery] PageQuery query)
    {
        var stores = _dbContext.Stores.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = PagingExtensions.ContainsPattern(query.Search);
            stores = stores.Where(store => EF.Functions.ILike(store.Name, pattern) || EF.Functions.ILike(store.Address, pattern));
        }

        var page = await stores
            .OrderBy(store => store.Name)
            .ThenBy(store => store.Id)
            .Select(store => new StoreResponse(store.Id, store.Name, store.Address))
            .ToPagedResponseAsync(query, HttpContext.RequestAborted);

        return Ok(page);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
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

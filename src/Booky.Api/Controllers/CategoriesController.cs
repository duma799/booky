using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.DTO.Common;
using Booky.Api.Paging;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Booky.Api.DTO;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public CategoriesController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpPost]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    public async Task<IActionResult> Create(CreateCategoryRequest request)
    {
        var category = new Category { Name = request.Name };
        _dbContext.Categories.Add(category);
        await _dbContext.SaveChangesAsync();
        return CreatedAtAction(
            nameof(GetById),
            new { id = category.Id },
            new CategoryResponse(category.Id, category.Name));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var category = await _dbContext.Categories.FindAsync(id);
        if (category is null)
        {
            throw new NotFoundException($"Category with ID {id} not found.");
        }

        return Ok(new CategoryResponse(category.Id, category.Name));
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] PageQuery query)
    {
        var categories = _dbContext.Categories.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = PagingExtensions.ContainsPattern(query.Search);
            categories = categories.Where(category => EF.Functions.ILike(category.Name, pattern));
        }

        var page = await categories
            .OrderBy(category => category.Name)
            .ThenBy(category => category.Id)
            .Select(category => new CategoryResponse(category.Id, category.Name))
            .ToPagedResponseAsync(query, HttpContext.RequestAborted);

        return Ok(page);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    public async Task<IActionResult> Update(int id, UpdateCategoryRequest request)
    {
        var category = await _dbContext.Categories.FindAsync(id);
        if (category is null)
        {
            throw new NotFoundException($"Category with ID {id} not found.");
        }

        category.Name = request.Name;
        await _dbContext.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _dbContext.Categories.FindAsync(id);
        if (category is null)
        {
            throw new NotFoundException($"Category with ID {id} not found.");
        }

        _dbContext.Categories.Remove(category);
        await _dbContext.SaveChangesAsync();
        return NoContent();
    }

}

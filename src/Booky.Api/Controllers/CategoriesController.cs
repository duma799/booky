using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Booky.Api.DTO;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Roles = BookyRoles.CatalogReaders)]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public CategoriesController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpPost]
    [Authorize(Roles = BookyRoles.SuperUser)]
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
            return NotFound();
        }

        return Ok(new CategoryResponse(category.Id, category.Name));
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var category = await _dbContext.Categories.Select(x => new CategoryResponse(x.Id, x.Name)).ToListAsync();
        return Ok(category);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = BookyRoles.SuperUser)]
    public async Task<IActionResult> Update(int id, UpdateCategoryRequest request)
   {
       var category = await _dbContext.Categories.FindAsync(id);
       if (category is null)
       {
           return NotFound();
       }

       category.Name = request.Name;
       await _dbContext.SaveChangesAsync();
       return NoContent();
   }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = BookyRoles.SuperUser)]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _dbContext.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        _dbContext.Categories.Remove(category);
        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException e)
        when (e.InnerException is PostgresException postgresException
              && postgresException.SqlState == PostgresErrorCodes.ForeignKeyViolation
              && postgresException.ConstraintName == "FK_Books_Categories_CategoryId")
        {
            return Conflict("В категории ещё есть книги.");
        }
        return NoContent();
    }

}

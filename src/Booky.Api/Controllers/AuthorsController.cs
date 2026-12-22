using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Booky.Api.DTO.Common;
using Booky.Api.Paging;
using Microsoft.AspNetCore.Mvc;
using Booky.Api.DTO.Authors;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[Route("api/authors")]
public sealed class AuthorsController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public AuthorsController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var author = await _dbContext.Authors.FindAsync(id);
        if (author is null)
        {
            throw new NotFoundException($"Author with ID {id} not found.");
        }

        var response = new AuthorResponse(author.Id, author.FirstName, author.LastName, author.Bio);
        return Ok(response);
    }

    [HttpPost]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    public async Task<IActionResult> Create(CreateAuthorRequest request)
    {
        var author = new Author
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            Bio = request.Bio
        };
        await _dbContext.Authors.AddAsync(author);
        await _dbContext.SaveChangesAsync();

        var response = new AuthorResponse(author.Id, author.FirstName, author.LastName, author.Bio);
        return CreatedAtAction(nameof(GetById), new { id = author.Id }, response);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] PageQuery query)
    {
        var authors = _dbContext.Authors.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = PagingExtensions.ContainsPattern(query.Search);
            authors = authors.Where(author => EF.Functions.ILike(author.FirstName + " " + author.LastName, pattern));
        }

        var page = await authors
            .OrderBy(author => author.LastName)
            .ThenBy(author => author.FirstName)
            .ThenBy(author => author.Id)
            .Select(author => new AuthorResponse(author.Id, author.FirstName, author.LastName, author.Bio))
            .ToPagedResponseAsync(query, HttpContext.RequestAborted);

        return Ok(page);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    public async Task<IActionResult> Update(int id, UpdateAuthorRequest request)
    {
        var author = await _dbContext.Authors.FindAsync(id);
        if (author is null)
        {
            throw new NotFoundException($"Author with ID {id} not found.");
        }

        author.FirstName = request.FirstName;
        author.LastName = request.LastName;
        author.Bio = request.Bio;
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    public async Task<IActionResult> Delete(int id)
    {
        var author = await _dbContext.Authors.FindAsync(id);
        if (author is null)
        {
            throw new NotFoundException($"Author with ID {id} not found.");
        }

        _dbContext.Authors.Remove(author);
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }
}

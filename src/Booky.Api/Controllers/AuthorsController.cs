using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.Errors;
using Microsoft.AspNetCore.Mvc;
using Booky.Api.DTO.Authors;
using Booky.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[Route("api/authors")]
public sealed class AuthorsController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public AuthorsController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AuthorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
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
    [ProducesResponseType<AuthorResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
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
    [ProducesResponseType<List<AuthorResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var authors = await _dbContext.Authors
            .Select(author => new AuthorResponse(author.Id, author.FirstName, author.LastName, author.Bio))
            .ToListAsync();

        return Ok(authors);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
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
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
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

using Booky.Api.Auth;
using Booky.Api.Data;
using Booky.Api.DTO.Books;
using Booky.Api.Entities;
using Booky.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.CatalogRead)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[Route("api/books")]
public sealed class BooksController : ControllerBase
{
    private readonly BookyDbContext _dbContext;

    public BooksController(BookyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<BookResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetById(int id)
    {
        var book = await SelectBookResponses(_dbContext.Books.Where(book => book.Id == id))
            .SingleOrDefaultAsync();
        if (book is null)
        {
            throw new NotFoundException($"Book with ID {id} not found.");
        }

        return Ok(book);
    }

    [HttpPost]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType<BookResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<IActionResult> Create(CreateBookRequest request)
    {
        var authors = await FindRelatedAuthorsAsync(request.CategoryId, request.AuthorIds);
        if (authors is null)
        {
            return ValidationProblem(ModelState);
        }

        var book = new Book
        {
            Title = request.Title,
            Description = request.Description,
            ISBN = request.ISBN,
            CategoryId = request.CategoryId,
            Authors = authors
        };
        _dbContext.Books.Add(book);
        await _dbContext.SaveChangesAsync();

        var response = new BookResponse(
            book.Id, book.Title, book.Description, book.ISBN, book.CategoryId,
            authors.Select(author => author.Id).ToArray());
        return CreatedAtAction(nameof(GetById), new { id = book.Id }, response);
    }

    [HttpGet]
    [ProducesResponseType<List<BookResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var books = await SelectBookResponses(_dbContext.Books).ToListAsync();
        return Ok(books);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Update(int id, UpdateBookRequest request)
    {
        var book = await _dbContext.Books
            .Include(book => book.Authors)
            .SingleOrDefaultAsync(book => book.Id == id);
        if (book is null)
        {
            throw new NotFoundException($"Book with ID {id} not found.");
        }

        var authors = await FindRelatedAuthorsAsync(request.CategoryId, request.AuthorIds);
        if (authors is null)
        {
            return ValidationProblem(ModelState);
        }

        book.Title = request.Title;
        book.Description = request.Description;
        book.ISBN = request.ISBN;
        book.CategoryId = request.CategoryId;
        book.Authors = authors;
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = BookyPolicies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await _dbContext.Books.FindAsync(id);
        if (book is null)
        {
            throw new NotFoundException($"Book with ID {id} not found.");
        }

        _dbContext.Books.Remove(book);
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    private static IQueryable<BookResponse> SelectBookResponses(IQueryable<Book> books)
    {
        return books.Select(book => new BookResponse(
            book.Id, book.Title, book.Description, book.ISBN, book.CategoryId,
            book.Authors.OrderBy(author => author.Id).Select(author => author.Id).ToArray()));
    }

    private async Task<List<Author>?> FindRelatedAuthorsAsync(int categoryId, int[] authorIds)
    {
        if (!await _dbContext.Categories.AnyAsync(category => category.Id == categoryId))
        {
            ModelState.AddModelError(nameof(CreateBookRequest.CategoryId), "The category does not exist.");
            return null;
        }

        var uniqueAuthorIds = authorIds.Distinct().ToArray();
        var authors = await _dbContext.Authors
            .Where(author => uniqueAuthorIds.Contains(author.Id))
            .OrderBy(author => author.Id)
            .ToListAsync();
        if (authors.Count != uniqueAuthorIds.Length)
        {
            ModelState.AddModelError(nameof(CreateBookRequest.AuthorIds), "One or more authors do not exist.");
            return null;
        }

        return authors;
    }
}

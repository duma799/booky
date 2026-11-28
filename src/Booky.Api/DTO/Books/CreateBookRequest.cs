namespace Booky.Api.DTO.Books;

public record CreateBookRequest(string Title, string Description, string ISBN, int CategoryId, int[] AuthorIds);

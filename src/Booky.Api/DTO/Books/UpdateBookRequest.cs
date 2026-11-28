namespace Booky.Api.DTO.Books;

public record UpdateBookRequest(string Title, string Description, string ISBN, int CategoryId, int[] AuthorIds);

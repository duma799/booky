namespace Booky.Api.DTO.Books;

public record BookResponse(int Id, string Title, string Description, string ISBN, int CategoryId, int[] AuthorIds);

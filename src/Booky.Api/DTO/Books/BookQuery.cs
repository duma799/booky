using Booky.Api.DTO.Common;

namespace Booky.Api.DTO.Books;

public sealed class BookQuery : PageQuery
{
    public const string SortById = "id";
    public const string SortByTitle = "title";

    public int? CategoryId { get; init; }
    public int? AuthorId { get; init; }
    public int? StoreId { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public string SortBy { get; init; } = SortById;
    public bool Descending { get; init; }
}

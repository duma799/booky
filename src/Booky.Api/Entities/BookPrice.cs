namespace Booky.Api.Entities;

public class BookPrice
{
    public required decimal Price { get; set; }
    public int BookId { get; set; }
    public int StoreId { get; set; }
    public Book Book { get; set; } = null!;
    public Store Store { get; set; } = null!;
}

namespace Booky.Api.Entities;

public class Book
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string ISBN { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public ICollection<Author> Authors { get; set; } = new List<Author>();
    public ICollection<BookPrice> BookPrices { get; set; } = new List<BookPrice>();

}

namespace Booky.Api.Entities;

public class Store
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Address { get; set; }
    public ICollection<BookPrice> BookPrices { get; set; } = new List<BookPrice>();
}

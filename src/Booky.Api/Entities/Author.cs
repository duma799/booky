namespace Booky.Api.Entities;

public class Author
{
    public int Id { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Bio { get; set; }
    public ICollection<Book> Books { get; set; } = new List<Book>();
}

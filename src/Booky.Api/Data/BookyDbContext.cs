using Microsoft.EntityFrameworkCore;
using Booky.Api.Entities;

namespace Booky.Api.Data;

public class BookyDbContext : DbContext
{
    public BookyDbContext(DbContextOptions<BookyDbContext> options)
        : base(options)
    {
    }

    public DbSet<Book> Books { get; set; } = null!;
    public DbSet<Author> Authors { get; set; } = null!;
    public DbSet<Category> Categories { get; set; } = null!;
    public DbSet<BookPrice> BookPrices { get; set; } = null!;
    public DbSet<Store> Stores { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Book>()
            .HasOne(book => book.Category)
            .WithMany()
            .HasForeignKey(book => book.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BookPrice>()
            .HasKey(price => new { price.BookId, price.StoreId });
    }
}

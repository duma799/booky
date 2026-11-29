using Booky.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Data;

public class BookyDbContext : IdentityDbContext<IdentityUser>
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

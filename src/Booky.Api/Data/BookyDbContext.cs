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
    public DbSet<Seller> Sellers { get; set; } = null!;
    public DbSet<Sale> Sales { get; set; } = null!;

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

        modelBuilder.Entity<Seller>(seller =>
        {
            seller.HasOne(s => s.User)
                .WithOne()
                .HasForeignKey<Seller>(s => s.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            seller.HasIndex(s => s.UserId).IsUnique();
            seller.HasOne(s => s.Store)
                .WithMany()
                .HasForeignKey(s => s.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Sale>(sale =>
        {
            sale.Property(s => s.UnitPrice).HasPrecision(10, 2);
            sale.HasOne(s => s.Seller)
                .WithMany()
                .HasForeignKey(s => s.SellerId)
                .OnDelete(DeleteBehavior.Restrict);
            sale.HasOne(s => s.Store)
                .WithMany()
                .HasForeignKey(s => s.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
            sale.HasOne(s => s.Book)
                .WithMany()
                .HasForeignKey(s => s.BookId)
                .OnDelete(DeleteBehavior.Restrict);
            sale.HasIndex(s => new { s.StoreId, s.SoldAt });
            sale.HasIndex(s => new { s.SellerId, s.SoldAt });
        });
    }
}

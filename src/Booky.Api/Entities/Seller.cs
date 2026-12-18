using Microsoft.AspNetCore.Identity;

namespace Booky.Api.Entities;

public class Seller
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public IdentityUser User { get; set; } = null!;
    public int StoreId { get; set; }
    public Store Store { get; set; } = null!;
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime HiredAt { get; set; }
}

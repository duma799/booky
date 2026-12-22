namespace Booky.Api.DTO.Sellers;

public record CreateSellerRequest(string Email, string Password, string FirstName, string LastName, int StoreId);

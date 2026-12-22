namespace Booky.Api.DTO.Sellers;

public record SellerResponse(
    int Id, string Email, string FirstName, string LastName, int StoreId, bool IsActive, DateTime HiredAt);

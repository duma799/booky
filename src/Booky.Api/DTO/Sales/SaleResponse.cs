namespace Booky.Api.DTO.Sales;

public record SaleResponse(
    int Id, int SellerId, int StoreId, int BookId, int Quantity,
    decimal UnitPrice, decimal TotalPrice, DateTime SoldAt);

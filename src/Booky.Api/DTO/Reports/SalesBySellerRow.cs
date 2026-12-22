namespace Booky.Api.DTO.Reports;

public record SalesBySellerRow(
    int SellerId, string SellerName, int StoreId, bool IsActive, int SalesCount, int BooksSold, decimal Revenue);

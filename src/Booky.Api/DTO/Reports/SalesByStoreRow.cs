namespace Booky.Api.DTO.Reports;

public record SalesByStoreRow(int StoreId, string StoreName, int SalesCount, int BooksSold, decimal Revenue);

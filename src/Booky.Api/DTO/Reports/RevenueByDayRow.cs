namespace Booky.Api.DTO.Reports;

public record RevenueByDayRow(DateOnly Date, int SalesCount, int BooksSold, decimal Revenue);

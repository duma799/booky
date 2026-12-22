namespace Booky.Api.DTO.Reports;

public record TopBookRow(int BookId, string Title, int SalesCount, int QuantitySold, decimal Revenue);

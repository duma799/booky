namespace Booky.Api.DTO.Reports;

public sealed class ReportQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int? StoreId { get; init; }
    public int Limit { get; init; } = 10;
}

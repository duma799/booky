namespace Booky.Api.DTO.Reports;

public record ReportResponse<T>(DateOnly From, DateOnly To, int? StoreId, IReadOnlyList<T> Items);

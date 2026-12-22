using Booky.Api.Data;
using Booky.Api.DTO.Reports;
using Booky.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Booky.Api.Services;

public sealed class ReportService(BookyDbContext dbContext)
{
    public async Task<List<SalesByStoreRow>> SalesByStoreAsync(ReportPeriod period, int? storeId)
    {
        return await Sales(period, storeId)
            .GroupBy(sale => new { sale.StoreId, sale.Store.Name })
            .Select(group => new
            {
                group.Key.StoreId,
                group.Key.Name,
                SalesCount = group.Count(),
                BooksSold = group.Sum(sale => sale.Quantity),
                Revenue = Math.Round(group.Sum(sale => sale.Quantity * sale.UnitPrice), 2)
            })
            .OrderByDescending(row => row.Revenue)
            .ThenBy(row => row.StoreId)
            .Select(row => new SalesByStoreRow(row.StoreId, row.Name, row.SalesCount, row.BooksSold, row.Revenue))
            .ToListAsync();
    }

    public async Task<List<TopBookRow>> TopBooksAsync(ReportPeriod period, int? storeId, int limit)
    {
        return await Sales(period, storeId)
            .GroupBy(sale => new { sale.BookId, sale.Book.Title })
            .Select(group => new
            {
                group.Key.BookId,
                group.Key.Title,
                SalesCount = group.Count(),
                QuantitySold = group.Sum(sale => sale.Quantity),
                Revenue = Math.Round(group.Sum(sale => sale.Quantity * sale.UnitPrice), 2)
            })
            .OrderByDescending(row => row.QuantitySold)
            .ThenByDescending(row => row.Revenue)
            .ThenBy(row => row.BookId)
            .Take(limit)
            .Select(row => new TopBookRow(row.BookId, row.Title, row.SalesCount, row.QuantitySold, row.Revenue))
            .ToListAsync();
    }

    public async Task<List<SalesBySellerRow>> SalesBySellerAsync(ReportPeriod period, int? storeId)
    {
        return await Sales(period, storeId)
            .GroupBy(sale => new
            {
                sale.SellerId,
                sale.Seller.FirstName,
                sale.Seller.LastName,
                sale.StoreId,
                sale.Seller.IsActive
            })
            .Select(group => new
            {
                group.Key.SellerId,
                SellerName = group.Key.FirstName + " " + group.Key.LastName,
                group.Key.StoreId,
                group.Key.IsActive,
                SalesCount = group.Count(),
                BooksSold = group.Sum(sale => sale.Quantity),
                Revenue = Math.Round(group.Sum(sale => sale.Quantity * sale.UnitPrice), 2)
            })
            .OrderByDescending(row => row.Revenue)
            .ThenBy(row => row.SellerId)
            .ThenBy(row => row.StoreId)
            .Select(row => new SalesBySellerRow(
                row.SellerId, row.SellerName, row.StoreId, row.IsActive, row.SalesCount, row.BooksSold, row.Revenue))
            .ToListAsync();
    }

    public async Task<List<RevenueByDayRow>> RevenueByDayAsync(ReportPeriod period, int? storeId)
    {
        var days = await Sales(period, storeId)
            .GroupBy(sale => DateOnly.FromDateTime(sale.SoldAt))
            .Select(group => new RevenueByDayRow(
                group.Key,
                group.Count(),
                group.Sum(sale => sale.Quantity),
                Math.Round(group.Sum(sale => sale.Quantity * sale.UnitPrice), 2)))
            .ToDictionaryAsync(row => row.Date);

        return Enumerable.Range(0, period.Days)
            .Select(offset => period.From.AddDays(offset))
            .Select(date => days.GetValueOrDefault(date) ?? new RevenueByDayRow(date, 0, 0, 0))
            .ToList();
    }

    private IQueryable<Sale> Sales(ReportPeriod period, int? storeId)
    {
        var sales = dbContext.Sales
            .Where(sale => sale.SoldAt >= period.StartUtc && sale.SoldAt < period.EndUtc);

        return storeId is null ? sales : sales.Where(sale => sale.StoreId == storeId);
    }
}

using Microsoft.EntityFrameworkCore;
using Qresto.Data;
using Qresto.ViewModels;

namespace Qresto.Services;

// Doanh thu chi lay tu hoa don da thanh toan, tinh theo thoi diem thu tien (PaidAt).
public class ReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ReportViewModel> BuildAsync(DateTime from, DateTime to, string groupBy)
    {
        from = from.Date;
        to = to.Date;
        if (to < from)
            (from, to) = (to, from);

        var end = to.AddDays(1);
        var invoices = await _db.Invoices.AsNoTracking()
            .Include(i => i.Items)
            .Where(i => i.PaidAt >= from && i.PaidAt < end)
            .ToListAsync();

        var vm = new ReportViewModel
        {
            From = from,
            To = to,
            GroupBy = groupBy == "thang" ? "thang" : "ngay",
            TotalRevenue = invoices.Sum(i => i.Total),
            TotalInvoices = invoices.Count
        };

        if (vm.GroupBy == "thang")
        {
            vm.Rows = invoices.GroupBy(i => new DateTime(i.PaidAt.Year, i.PaidAt.Month, 1))
                .OrderBy(g => g.Key)
                .Select(g => new RevenueRow
                {
                    Date = g.Key,
                    Label = g.Key.ToString("MM/yyyy"),
                    InvoiceCount = g.Count(),
                    Total = g.Sum(i => i.Total)
                }).ToList();
        }
        else
        {
            vm.Rows = invoices.GroupBy(i => i.PaidAt.Date)
                .OrderBy(g => g.Key)
                .Select(g => new RevenueRow
                {
                    Date = g.Key,
                    Label = g.Key.ToString("dd/MM/yyyy"),
                    InvoiceCount = g.Count(),
                    Total = g.Sum(i => i.Total)
                }).ToList();
        }

        // Mon ban chay: gom theo mon goc (MenuItemId). Ten lay theo ban sao moi nhat
        // de neu quan ly doi ten mon giua chung thi van tinh chung mot mon.
        vm.TopItems = invoices.OrderBy(i => i.PaidAt)
            .SelectMany(i => i.Items)
            .GroupBy(x => x.MenuItemId?.ToString() ?? "ten:" + x.ItemName)
            .Select(g => new TopItemRow
            {
                MenuItemId = g.First().MenuItemId,
                Name = g.Last().ItemName,
                Quantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.LineTotal)
            })
            .OrderByDescending(x => x.Quantity).ThenByDescending(x => x.Revenue)
            .Take(10)
            .ToList();

        return vm;
    }
}

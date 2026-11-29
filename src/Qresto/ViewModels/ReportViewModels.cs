namespace Qresto.ViewModels;

public class RevenueRow
{
    public string Label { get; set; } = "";
    public DateTime Date { get; set; }
    public int InvoiceCount { get; set; }
    public int Total { get; set; }
}

public class TopItemRow
{
    public int? MenuItemId { get; set; }
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public int Revenue { get; set; }
}

public class ReportViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public string GroupBy { get; set; } = "ngay";
    public List<RevenueRow> Rows { get; set; } = new();
    public List<TopItemRow> TopItems { get; set; } = new();
    public int TotalRevenue { get; set; }
    public int TotalInvoices { get; set; }
}

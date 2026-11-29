using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qresto.Helpers;
using Qresto.Services;

namespace Qresto.Controllers;

[Authorize(Roles = Roles.QuanLy)]
public class BaoCaoController : Controller
{
    private readonly ReportService _report;

    public BaoCaoController(ReportService report)
    {
        _report = report;
    }

    public async Task<IActionResult> Index(DateTime? tuNgay, DateTime? denNgay, string nhom = "ngay")
    {
        var to = denNgay ?? DateTime.Today;
        var from = tuNgay ?? new DateTime(to.Year, to.Month, 1);
        return View(await _report.BuildAsync(from, to, nhom));
    }
}

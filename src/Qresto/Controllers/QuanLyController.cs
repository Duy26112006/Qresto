using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qresto.Helpers;
using Qresto.Services;

namespace Qresto.Controllers;

[Authorize(Roles = Roles.QuanLy)]
public class QuanLyController : StaffBaseController
{
    private readonly StaffBoardService _board;
    private readonly ReportService _report;
    private readonly TableService _tables;

    public QuanLyController(StaffBoardService board, ReportService report, TableService tables)
    {
        _board = board;
        _report = report;
        _tables = tables;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.HomNay = await _report.BuildAsync(DateTime.Today, DateTime.Today, "ngay");
        return View(await _board.GetTableCardsAsync());
    }

    // Tra cuu cac phien da ket thuc
    public async Task<IActionResult> LichSu(DateTime? ngay, int? banId)
    {
        ViewBag.Ngay = ngay;
        ViewBag.BanId = banId;
        ViewBag.Ban = await _tables.GetAllAsync();
        return View(await _board.GetSessionHistoryAsync(ngay, banId));
    }
}

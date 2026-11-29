using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qresto.Helpers;
using Qresto.Models;
using Qresto.Services;

namespace Qresto.Controllers;

[Authorize(Roles = Roles.BepHoacQuanLy)]
public class BepController : StaffBaseController
{
    private readonly StaffBoardService _board;
    private readonly OrderItemService _items;
    private readonly MenuService _menu;

    public BepController(StaffBoardService board, OrderItemService items, MenuService menu)
    {
        _board = board;
        _items = items;
        _menu = menu;
    }

    public IActionResult Index()
    {
        return View();
    }

    public async Task<IActionResult> BangBep()
    {
        return PartialView("_BangBep", await _board.GetKitchenBoardAsync());
    }

    public async Task<IActionResult> TinhTrangMon()
    {
        return PartialView("_TinhTrangMon", (await _board.GetKitchenBoardAsync()).MenuItems);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> BatDau(int id, int version) =>
        RunAsync(() => _items.StartCookingAsync(id, version, Actor), "Đã bắt đầu làm món.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SanSang(int id, int version) =>
        RunAsync(() => _items.MarkReadyAsync(id, version, Actor), "Đã báo món sẵn sàng phục vụ.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> HoanTac(int id, int version, string reason) =>
        RunAsync(() => _items.UndoReadyAsync(id, version, reason, Actor), "Đã chuyển món về Đang chế biến.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> BaoSuCo(int id, int version, string note) =>
        RunAsync(() => _items.ReportIncidentAsync(id, version, note, Actor), "Đã báo sự cố cho phục vụ.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DoiTinhTrang(int id, MenuItemStatus status) =>
        RunAsync(() => _menu.ChangeStatusAsync(id, status, Actor),
            status == MenuItemStatus.TamHet ? "Đã đánh dấu món tạm hết." : "Món đã bán lại.");
}

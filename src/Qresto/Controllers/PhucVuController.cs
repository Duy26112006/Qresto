using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qresto.Helpers;
using Qresto.Services;

namespace Qresto.Controllers;

[Authorize(Roles = Roles.PhucVuHoacQuanLy)]
public class PhucVuController : StaffBaseController
{
    private readonly StaffBoardService _board;
    private readonly OrderItemService _items;
    private readonly SupportService _support;
    private readonly PaymentService _payment;
    private readonly DiningSessionService _sessions;

    public PhucVuController(StaffBoardService board, OrderItemService items, SupportService support,
        PaymentService payment, DiningSessionService sessions)
    {
        _board = board;
        _items = items;
        _support = support;
        _payment = payment;
        _sessions = sessions;
    }

    // Man hinh chinh cua phuc vu: viec can lam + so do ban
    public IActionResult Index()
    {
        return View();
    }

    // Phan danh sach, JS tai lai moi khi co thong bao SignalR
    public async Task<IActionResult> BangViec()
    {
        return PartialView("_BangViec", await _board.GetWaiterBoardAsync());
    }

    public async Task<IActionResult> SoDoBan()
    {
        return PartialView("_SoDoBan", await _board.GetTableCardsAsync());
    }

    // Chi tiet mot phien (mot luot khach)
    public async Task<IActionResult> Phien(int id)
    {
        var detail = await _board.GetSessionDetailAsync(id);
        if (detail == null)
            return NotFound();
        return View(detail);
    }

    public async Task<IActionResult> ChiTietPhien(int id)
    {
        var detail = await _board.GetSessionDetailAsync(id);
        if (detail == null)
            return NotFound();
        return PartialView("_ChiTietPhien", detail);
    }

    // ===== Dong mon =====

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> XacNhan(int id, int version, string? returnUrl) =>
        RunAsync(() => _items.ConfirmAsync(id, version, Actor), "Đã xác nhận món, bếp sẽ nhận được.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> TuChoi(int id, int version, string reason, string? returnUrl) =>
        RunAsync(() => _items.RejectAsync(id, version, reason, Actor), "Đã từ chối món.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DaGiao(int id, int version, string? returnUrl) =>
        RunAsync(() => _items.MarkServedAsync(id, version, Actor), "Đã ghi nhận giao món.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> HuyMon(int id, int version, string reason, string? returnUrl) =>
        RunAsync(() => _items.CancelByStaffAsync(id, version, reason, Actor), "Đã hủy món.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> GiaiQuyetSuCo(int id, int version, string note, string? returnUrl) =>
        RunAsync(() => _items.ResolveIncidentAsync(id, version, note, Actor), "Đã giải quyết sự cố, món tiếp tục được xử lý.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> XuLyYeuCauHuy(int id, bool approve, string? note, string? returnUrl) =>
        RunAsync(() => _items.HandleCancelRequestAsync(id, approve, note, Actor),
            approve ? "Đã duyệt hủy món." : "Đã từ chối yêu cầu hủy, món tiếp tục được xử lý.", returnUrl);

    // ===== Ho tro tai ban =====

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> TiepNhanHoTro(int id, string? returnUrl) =>
        RunAsync(() => _support.AcceptAsync(id, Actor), "Đã tiếp nhận yêu cầu.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> HoanTatHoTro(int id, string? returnUrl) =>
        RunAsync(() => _support.CompleteAsync(id, Actor), "Đã hoàn tất yêu cầu.", returnUrl);

    // ===== Phien =====

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> BatDauThanhToan(int id, string? returnUrl) =>
        RunAsync(() => _payment.StartByStaffAsync(id, Actor), "Bàn đã chuyển sang Chờ thanh toán.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> MoLaiPhucVu(int id, string? returnUrl) =>
        RunAsync(() => _sessions.ReopenForOrderingAsync(id, Actor), "Bàn đã được gọi món tiếp.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> HuyPhien(int id, string reason, string? returnUrl) =>
        RunAsync(() => _sessions.CancelSessionAsync(id, reason, Actor), "Đã hủy phiên, không lập hóa đơn.", returnUrl);
}

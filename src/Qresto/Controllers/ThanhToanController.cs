using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qresto.Helpers;
using Qresto.Models;
using Qresto.Services;

namespace Qresto.Controllers;

[Authorize(Roles = Roles.PhucVuHoacQuanLy)]
public class ThanhToanController : StaffBaseController
{
    private readonly PaymentService _payment;

    public ThanhToanController(PaymentService payment)
    {
        _payment = payment;
    }

    // Man hinh tinh tien cua mot phien
    public async Task<IActionResult> Index(int id)
    {
        try
        {
            var summary = await _payment.GetSummaryAsync(id);
            if (summary.Session.Invoice != null)
                return RedirectToAction(nameof(HoaDon), new { id = summary.Session.Invoice.Id });
            return View(summary);
        }
        catch (BusinessException)
        {
            return NotFound();
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> XacNhan(int id, int total, int version, PaymentMethod method)
    {
        // gia tri gui len khong doi duoc sang enum thi khong ngam coi la tien mat
        if (!ModelState.IsValid)
        {
            TempData["Loi"] = "Phương thức thanh toán không hợp lệ.";
            return RedirectToAction(nameof(Index), new { id });
        }
        try
        {
            var invoice = await _payment.ConfirmAsync(id, total, version, method, Actor);
            TempData["ThongBao"] = "Đã thu tiền và đóng phiên. Bàn sẵn sàng cho lượt khách sau.";
            return RedirectToAction(nameof(HoaDon), new { id = invoice.Id });
        }
        catch (BusinessException ex)
        {
            TempData["Loi"] = ex.Message;
            return RedirectToAction(nameof(Index), new { id });
        }
    }

    public async Task<IActionResult> HoaDon(int id)
    {
        var invoice = await _payment.GetInvoiceAsync(id);
        if (invoice == null)
            return NotFound();
        return View(invoice);
    }

    [Authorize(Roles = Roles.QuanLy)]
    public async Task<IActionResult> DanhSach(DateTime? tuNgay, DateTime? denNgay)
    {
        tuNgay ??= DateTime.Today.AddDays(-7);
        denNgay ??= DateTime.Today;
        ViewBag.TuNgay = tuNgay.Value;
        ViewBag.DenNgay = denNgay.Value;
        return View(await _payment.GetInvoicesAsync(tuNgay, denNgay));
    }
}

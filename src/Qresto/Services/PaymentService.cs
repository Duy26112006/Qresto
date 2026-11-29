using Microsoft.EntityFrameworkCore;
using Qresto.Data;
using Qresto.Helpers;
using Qresto.Models;
using Qresto.ViewModels;

namespace Qresto.Services;

public class PaymentService
{
    private readonly AppDbContext _db;
    private readonly DiningSessionService _sessions;
    private readonly IStaffNotifier _notifier;

    public PaymentService(AppDbContext db, DiningSessionService sessions, IStaffNotifier notifier)
    {
        _db = db;
        _sessions = sessions;
        _notifier = notifier;
    }

    // Khach bam Yeu cau thanh toan
    public async Task RequestByGuestAsync(DiningSession session, string guestKey)
    {
        await MoveToWaitingAsync(session.Id, null, guestKey);
    }

    // Phuc vu/quan ly bam Bat dau thanh toan
    public async Task StartByStaffAsync(int sessionId, StaffActor actor)
    {
        if (!actor.IsWaiter)
            throw new BusinessException(ErrorCodes.NotAllowed, "Bạn không có quyền bắt đầu thanh toán.");
        await MoveToWaitingAsync(sessionId, actor, null);
    }

    private async Task MoveToWaitingAsync(int sessionId, StaffActor? actor, string? guestKey)
    {
        int tableId = await _db.InTransactionAsync(async () =>
        {
            var session = await _db.DiningSessions.FirstOrDefaultAsync(s => s.Id == sessionId)
                ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy phiên phục vụ.");

            if (session.Status == SessionStatus.ChoThanhToan)
                return session.DiningTableId; // da cho thanh toan roi, bam lai khong sao
            if (session.Status != SessionStatus.DangPhucVu)
                throw new BusinessException(ErrorCodes.StaleSession, "Lượt phục vụ đã kết thúc.");

            session.Status = SessionStatus.ChoThanhToan;
            session.PaymentVersion++;
            _db.AddLog(actor == null ? "KhachYeuCauThanhToan" : "BatDauThanhToan", actor, session.Id,
                from: nameof(SessionStatus.DangPhucVu), to: nameof(SessionStatus.ChoThanhToan), guestKey: guestKey);
            await _db.SaveChangesAsync();
            return session.DiningTableId;
        });

        await _notifier.NotifyAsync("phien", tableId);
    }

    public async Task<PaymentSummary> GetSummaryAsync(int sessionId)
    {
        var session = await _db.DiningSessions.AsNoTracking()
            .Include(s => s.DiningTable)
            .Include(s => s.Invoice)
            .FirstOrDefaultAsync(s => s.Id == sessionId)
            ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy phiên phục vụ.");

        var items = await _db.OrderItems.AsNoTracking()
            .Include(i => i.CancelRequests)
            .Where(i => i.Order!.DiningSessionId == sessionId)
            .OrderBy(i => i.OrderId).ThenBy(i => i.Id)
            .ToListAsync();

        var summary = new PaymentSummary
        {
            Session = session,
            TableName = session.DiningTable?.Name ?? "",
            Items = items,
            Subtotal = items.Where(i => i.IsChargeable).Sum(i => i.LineTotal),
            PendingTotal = items.Where(i => i.Status == OrderItemStatus.ChoXacNhan).Sum(i => i.LineTotal),
            PaymentVersion = session.PaymentVersion
        };
        summary.Blockers = GetBlockers(session, items, session.Invoice != null);
        return summary;
    }

    // Cac dieu kien chot tien theo muc 6 tai lieu nghiep vu
    private static List<string> GetBlockers(DiningSession session, List<OrderItem> items, bool hasInvoice)
    {
        var list = new List<string>();
        if (hasInvoice)
            list.Add("Phiên đã có hóa đơn.");
        if (session.Status != SessionStatus.ChoThanhToan)
            list.Add("Bàn chưa ở trạng thái Chờ thanh toán.");
        if (!items.Any(i => i.Status == OrderItemStatus.DaPhucVu))
            list.Add("Chưa có món nào đã phục vụ. Nếu khách không dùng món nào, hãy hủy phiên không thu tiền.");

        var chuaXong = items.Where(i => i.Status != OrderItemStatus.DaPhucVu
            && i.Status != OrderItemStatus.DaHuy && i.Status != OrderItemStatus.BiTuChoi).ToList();
        foreach (var i in chuaXong)
            list.Add($"Còn món chưa giao: {i.ItemName} x{i.Quantity} ({i.Status.Text()}).");

        if (items.Any(i => i.CancelRequests.Any(c => c.Status == CancelRequestStatus.ChoDuyet)))
            list.Add("Còn yêu cầu hủy món đang chờ duyệt.");
        if (items.Any(i => i.HasIncident))
            list.Add("Còn sự cố món chưa giải quyết.");
        return list;
    }

    // Xac nhan da thu tien. Kiem tra lai moi dieu kien, tao hoa don, dong phien va thu hoi quyen khach trong 1 giao dich.
    public async Task<Invoice> ConfirmAsync(int sessionId, int expectedTotal, int expectedVersion,
        PaymentMethod method, StaffActor actor)
    {
        if (!actor.IsWaiter)
            throw new BusinessException(ErrorCodes.NotAllowed, "Bạn không có quyền xác nhận thu tiền.");
        if (!Enum.IsDefined(method))
            throw new BusinessException(ErrorCodes.InvalidInput, "Phương thức thanh toán không hợp lệ.");

        Invoice invoice;
        try
        {
            invoice = await _db.InTransactionAsync(async () =>
            {
                var session = await _db.DiningSessions.Include(s => s.DiningTable)
                    .FirstOrDefaultAsync(s => s.Id == sessionId)
                    ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy phiên phục vụ.");

                bool hasInvoice = await _db.Invoices.AnyAsync(i => i.DiningSessionId == sessionId);
                var items = await _db.OrderItems.Include(i => i.CancelRequests)
                    .Where(i => i.Order!.DiningSessionId == sessionId).ToListAsync();

                var blockers = GetBlockers(session, items, hasInvoice);
                if (blockers.Count > 0)
                    throw new BusinessException(ErrorCodes.Conflict, string.Join(" ", blockers));

                int total = items.Where(i => i.Status == OrderItemStatus.DaPhucVu).Sum(i => i.LineTotal);
                if (total != expectedTotal || session.PaymentVersion != expectedVersion)
                    throw new BusinessException(ErrorCodes.Conflict,
                        "Thông tin thanh toán đã thay đổi, vui lòng kiểm tra lại.");

                var inv = new Invoice
                {
                    DiningSessionId = session.Id,
                    TableName = session.DiningTable!.Name,
                    Total = total,
                    PaymentMethod = method,
                    PaidAt = DateTime.Now,
                    CashierId = actor.Id,
                    CashierName = actor.Name
                };
                foreach (var i in items.Where(i => i.Status == OrderItemStatus.DaPhucVu).OrderBy(i => i.Id))
                {
                    inv.Items.Add(new InvoiceItem
                    {
                        OrderItemId = i.Id,
                        MenuItemId = i.MenuItemId,
                        ItemName = i.ItemName,
                        Quantity = i.Quantity,
                        UnitPrice = i.UnitPrice,
                        LineTotal = i.LineTotal
                    });
                }
                _db.Invoices.Add(inv);

                session.Status = SessionStatus.DaDong;
                await _sessions.EndSessionAsync(session, actor);
                _db.AddLog("ThuTien", actor, session.Id, from: nameof(SessionStatus.ChoThanhToan),
                    to: nameof(SessionStatus.DaDong), reason: $"{total.Vnd()} - {method.Text()}");

                await _db.SaveChangesAsync();
                return inv;
            });
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Nhan vien khac vua chot truoc, unique index tren DiningSessionId chan hoa don thu hai
            throw new BusinessException(ErrorCodes.Conflict, "Phiên này vừa được nhân viên khác xác nhận thu tiền.");
        }

        await _notifier.NotifyAsync("phien", invoice.DiningSession?.DiningTableId);
        return invoice;
    }

    public async Task<List<Invoice>> GetInvoicesAsync(DateTime? from, DateTime? to)
    {
        var q = _db.Invoices.AsNoTracking().AsQueryable();
        if (from != null)
            q = q.Where(i => i.PaidAt >= from.Value.Date);
        if (to != null)
            q = q.Where(i => i.PaidAt < to.Value.Date.AddDays(1));
        return await q.OrderByDescending(i => i.PaidAt).ToListAsync();
    }

    public Task<Invoice?> GetInvoiceAsync(int id)
    {
        return _db.Invoices.AsNoTracking().Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == id);
    }
}

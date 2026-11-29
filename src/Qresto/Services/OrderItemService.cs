using Microsoft.EntityFrameworkCore;
using Qresto.Data;
using Qresto.Helpers;
using Qresto.Models;

namespace Qresto.Services;

// Xu ly dong mon: phuc vu xac nhan/tu choi/giao, bep che bien, huy, su co.
// Moi thao tac deu kiem tra lai vai tro, trang thai hien tai va phien ban dong o server.
public class OrderItemService
{
    private readonly AppDbContext _db;
    private readonly IStaffNotifier _notifier;

    public OrderItemService(AppDbContext db, IStaffNotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    // ===== Phuc vu =====

    public Task ConfirmAsync(int itemId, int? version, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "XacNhan", (item, session) =>
        {
            RequireWaiter(actor);
            RequireStatus(item, OrderItemStatus.ChoXacNhan);
            RequireNoPendingCancel(item);
            item.Status = OrderItemStatus.ChoCheBien;
            item.ConfirmedAt = DateTime.Now;
            return null;
        });

    public Task RejectAsync(int itemId, int? version, string reason, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "TuChoi", (item, session) =>
        {
            RequireWaiter(actor);
            RequireReason(reason);
            RequireStatus(item, OrderItemStatus.ChoXacNhan);
            item.Status = OrderItemStatus.BiTuChoi;
            item.RejectReason = reason.Trim();
            CloseCancelRequests(item, actor, "Món đã bị từ chối");
            return reason.Trim();
        });

    public Task MarkServedAsync(int itemId, int? version, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "DaGiao", (item, session) =>
        {
            RequireWaiter(actor);
            RequireStatus(item, OrderItemStatus.SanSangPhucVu);
            RequireNoIncident(item);
            item.Status = OrderItemStatus.DaPhucVu;
            item.ServedAt = DateTime.Now;
            return null;
        });

    // Huy truc tiep: truoc che bien thi phuc vu hoac quan ly, da bat dau lam ma chua giao thi chi quan ly
    public Task CancelByStaffAsync(int itemId, int? version, string reason, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "HuyMon", (item, session) =>
        {
            RequireReason(reason);
            switch (item.Status)
            {
                case OrderItemStatus.ChoXacNhan:
                case OrderItemStatus.ChoCheBien:
                    RequireWaiter(actor);
                    break;
                case OrderItemStatus.DangCheBien:
                case OrderItemStatus.SanSangPhucVu:
                    if (!actor.IsManager)
                        throw new BusinessException(ErrorCodes.NotAllowed,
                            "Món đã bắt đầu chế biến, chỉ quản lý được hủy.");
                    break;
                default:
                    throw new BusinessException(ErrorCodes.Conflict,
                        $"Món đang ở trạng thái {item.Status.Text()} nên không thể hủy.");
            }
            item.Status = OrderItemStatus.DaHuy;
            item.CancelReason = reason.Trim();
            ClearIncident(item);
            CloseCancelRequests(item, actor, "Nhân viên đã hủy món");
            return reason.Trim();
        });

    // ===== Bep =====

    public Task StartCookingAsync(int itemId, int? version, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "BatDauLam", (item, session) =>
        {
            RequireKitchen(actor);
            RequireStatus(item, OrderItemStatus.ChoCheBien);
            RequireNoPendingCancel(item);
            RequireNoIncident(item);
            item.Status = OrderItemStatus.DangCheBien;
            item.StartedAt = DateTime.Now;
            return null;
        });

    public Task MarkReadyAsync(int itemId, int? version, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "SanSang", (item, session) =>
        {
            RequireKitchen(actor);
            RequireStatus(item, OrderItemStatus.DangCheBien);
            RequireNoIncident(item);
            item.Status = OrderItemStatus.SanSangPhucVu;
            item.ReadyAt = DateTime.Now;
            return null;
        });

    // Bep bam nham San sang: dua ve Dang che bien, giu nguyen gio xac nhan de khong reset dong ho cho
    public Task UndoReadyAsync(int itemId, int? version, string reason, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "HoanTac", (item, session) =>
        {
            RequireKitchen(actor);
            RequireReason(reason);
            RequireStatus(item, OrderItemStatus.SanSangPhucVu);
            item.Status = OrderItemStatus.DangCheBien;
            item.ReadyAt = null;
            return reason.Trim();
        });

    public Task ReportIncidentAsync(int itemId, int? version, string note, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "BaoSuCo", (item, session) =>
        {
            RequireKitchen(actor);
            if (string.IsNullOrWhiteSpace(note))
                throw new BusinessException(ErrorCodes.InvalidInput, "Vui lòng nhập nội dung sự cố.");
            if (item.Status != OrderItemStatus.ChoCheBien && item.Status != OrderItemStatus.DangCheBien
                && item.Status != OrderItemStatus.SanSangPhucVu)
                throw new BusinessException(ErrorCodes.Conflict, "Chỉ báo sự cố cho món đang ở bếp.");
            if (item.HasIncident)
                throw new BusinessException(ErrorCodes.Conflict, "Món này đã có sự cố chưa giải quyết.");
            item.HasIncident = true;
            item.IncidentNote = note.Trim();
            item.IncidentReportedAt = DateTime.Now;
            return note.Trim();
        }, keepStatus: true);

    // Phuc vu/quan ly da trao doi voi khach va cho mon tiep tuc
    public Task ResolveIncidentAsync(int itemId, int? version, string note, StaffActor actor) =>
        ChangeAsync(itemId, version, actor, "GiaiQuyetSuCo", (item, session) =>
        {
            RequireWaiter(actor);
            if (!item.HasIncident)
                throw new BusinessException(ErrorCodes.Conflict, "Món này không có sự cố.");
            if (string.IsNullOrWhiteSpace(note))
                throw new BusinessException(ErrorCodes.InvalidInput, "Vui lòng ghi cách xử lý sự cố.");
            ClearIncident(item);
            return note.Trim();
        }, keepStatus: true);

    // ===== Yeu cau huy cua khach =====

    public async Task CreateCancelRequestAsync(int sessionId, int itemId, string reason, string guestKey)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new BusinessException(ErrorCodes.InvalidInput, "Vui lòng nhập lý do hủy.");
        if (reason.Trim().Length > 300)
            throw new BusinessException(ErrorCodes.InvalidInput, "Lý do tối đa 300 ký tự.");

        int tableId = await _db.InTransactionAsync(async () =>
        {
            var item = await LoadItemAsync(itemId);
            var session = item.Order!.DiningSession!;
            if (session.Id != sessionId)
                throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy món trong bàn của bạn.");
            if (item.Order.GuestKey != guestKey)
                throw new BusinessException(ErrorCodes.NotAllowed, "Bạn chỉ có thể yêu cầu hủy món do mình gọi.");
            if (item.Status != OrderItemStatus.ChoXacNhan && item.Status != OrderItemStatus.ChoCheBien)
                throw new BusinessException(ErrorCodes.Conflict, "Món đã bắt đầu chế biến hoặc đã xử lý xong nên không thể yêu cầu hủy.");
            if (item.CancelRequests.Any(c => c.Status == CancelRequestStatus.ChoDuyet))
                throw new BusinessException(ErrorCodes.Conflict, "Món này đã có yêu cầu hủy đang chờ duyệt.");

            _db.CancelRequests.Add(new CancelRequest
            {
                OrderItemId = item.Id,
                GuestKey = guestKey,
                Reason = reason.Trim(),
                CreatedAt = DateTime.Now
            });
            item.Version++;
            session.PaymentVersion++;
            _db.AddLog("YeuCauHuy", null, session.Id, item.Id, reason: reason.Trim(), guestKey: guestKey);
            await _db.SaveChangesAsync();
            return session.DiningTableId;
        });

        await _notifier.NotifyAsync("huy", tableId);
    }

    public async Task HandleCancelRequestAsync(int requestId, bool approve, string? note, StaffActor actor)
    {
        RequireWaiter(actor);
        int tableId = await _db.InTransactionAsync(async () =>
        {
            var req = await _db.CancelRequests.FirstOrDefaultAsync(c => c.Id == requestId)
                ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy yêu cầu hủy.");
            if (req.Status != CancelRequestStatus.ChoDuyet)
                throw new BusinessException(ErrorCodes.Conflict, "Yêu cầu này đã được xử lý.");

            var item = await LoadItemAsync(req.OrderItemId);
            var session = item.Order!.DiningSession!;

            req.HandledAt = DateTime.Now;
            req.HandledById = actor.Id;
            req.HandleNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

            if (approve)
            {
                // Luc cho duyet thi da chan xac nhan va bat dau lam nen mon van o 2 trang thai nay
                if (item.Status != OrderItemStatus.ChoXacNhan && item.Status != OrderItemStatus.ChoCheBien)
                    throw new BusinessException(ErrorCodes.Conflict, "Món đã đổi trạng thái, không thể duyệt hủy.");
                req.Status = CancelRequestStatus.DaDuyet;
                var from = item.Status.ToString();
                item.Status = OrderItemStatus.DaHuy;
                item.CancelReason = "Khách yêu cầu: " + req.Reason;
                ClearIncident(item);
                _db.AddLog("DuyetHuy", actor, session.Id, item.Id, from, item.Status.ToString(), req.Reason);
            }
            else
            {
                req.Status = CancelRequestStatus.KhongDuyet;
                _db.AddLog("KhongDuyetHuy", actor, session.Id, item.Id, reason: req.HandleNote);
            }

            item.Version++;
            session.PaymentVersion++;
            await _db.SaveChangesAsync();
            return session.DiningTableId;
        });

        await _notifier.NotifyAsync("huy", tableId);
    }

    // ===== Phan dung chung =====

    private async Task<OrderItem> LoadItemAsync(int itemId)
    {
        return await _db.OrderItems
            .Include(i => i.Order).ThenInclude(o => o!.DiningSession)
            .Include(i => i.CancelRequests)
            .FirstOrDefaultAsync(i => i.Id == itemId)
            ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy món.");
    }

    // action tra ve ly do/ghi chu de ghi lich su
    private async Task ChangeAsync(int itemId, int? version, StaffActor actor, string actionName,
        Func<OrderItem, DiningSession, string?> action, bool keepStatus = false)
    {
        int tableId = await _db.InTransactionAsync(async () =>
        {
            var item = await LoadItemAsync(itemId);
            var session = item.Order!.DiningSession!;

            if (version != null && item.Version != version)
                throw new BusinessException(ErrorCodes.Conflict,
                    "Món vừa được người khác cập nhật. Danh sách đã được tải lại, vui lòng kiểm tra rồi thao tác lại.");
            if (!session.IsActive)
                throw new BusinessException(ErrorCodes.Conflict, "Phiên phục vụ đã kết thúc.");

            var from = item.Status.ToString();
            var reason = action(item, session);
            item.Version++;
            session.PaymentVersion++;

            _db.AddLog(actionName, actor, session.Id, item.Id, from,
                keepStatus ? from : item.Status.ToString(), reason);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new BusinessException(ErrorCodes.Conflict,
                    "Món vừa được người khác cập nhật. Vui lòng tải lại rồi thao tác lại.");
            }
            return session.DiningTableId;
        });

        await _notifier.NotifyAsync("mon", tableId);
    }

    private static void RequireWaiter(StaffActor actor)
    {
        if (!actor.IsWaiter)
            throw new BusinessException(ErrorCodes.NotAllowed, "Chỉ phục vụ hoặc quản lý được thực hiện thao tác này.");
    }

    private static void RequireKitchen(StaffActor actor)
    {
        if (!actor.IsKitchen)
            throw new BusinessException(ErrorCodes.NotAllowed, "Chỉ bếp hoặc quản lý được thực hiện thao tác này.");
    }

    private static void RequireReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new BusinessException(ErrorCodes.InvalidInput, "Vui lòng nhập lý do.");
        if (reason.Trim().Length > 300)
            throw new BusinessException(ErrorCodes.InvalidInput, "Lý do tối đa 300 ký tự.");
    }

    private static void RequireStatus(OrderItem item, OrderItemStatus expected)
    {
        if (item.Status != expected)
            throw new BusinessException(ErrorCodes.Conflict,
                $"Món đang ở trạng thái {item.Status.Text()}, không thể thực hiện thao tác này.");
    }

    private static void RequireNoPendingCancel(OrderItem item)
    {
        if (item.CancelRequests.Any(c => c.Status == CancelRequestStatus.ChoDuyet))
            throw new BusinessException(ErrorCodes.Conflict, "Khách đang yêu cầu hủy món này, hãy xử lý yêu cầu hủy trước.");
    }

    private static void RequireNoIncident(OrderItem item)
    {
        if (item.HasIncident)
            throw new BusinessException(ErrorCodes.Conflict, "Món đang có sự cố chưa giải quyết.");
    }

    private static void ClearIncident(OrderItem item)
    {
        item.HasIncident = false;
    }

    // Mon bi huy/tu choi thi yeu cau huy dang cho cung ket thuc
    private static void CloseCancelRequests(OrderItem item, StaffActor actor, string note)
    {
        foreach (var c in item.CancelRequests.Where(c => c.Status == CancelRequestStatus.ChoDuyet))
        {
            // mon da khong con duoc phuc vu nua nen coi nhu yeu cau huy da dat
            c.Status = CancelRequestStatus.DaDuyet;
            c.HandledAt = DateTime.Now;
            c.HandledById = actor.Id;
            c.HandleNote = note;
        }
    }
}

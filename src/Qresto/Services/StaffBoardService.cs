using Microsoft.EntityFrameworkCore;
using Qresto.Data;
using Qresto.Models;
using Qresto.ViewModels;

namespace Qresto.Services;

// Cac truy van chi doc cho man hinh phuc vu, bep va chi tiet phien
public class StaffBoardService
{
    private readonly AppDbContext _db;
    private readonly PaymentService _payment;

    public StaffBoardService(AppDbContext db, PaymentService payment)
    {
        _db = db;
        _payment = payment;
    }

    private IQueryable<OrderItem> ActiveItems()
    {
        return _db.OrderItems.AsNoTracking()
            .Include(i => i.Order).ThenInclude(o => o!.DiningSession).ThenInclude(s => s!.DiningTable)
            .Include(i => i.CancelRequests)
            .Where(i => i.Order!.DiningSession!.Status == SessionStatus.DangPhucVu
                     || i.Order!.DiningSession!.Status == SessionStatus.ChoThanhToan);
    }

    public async Task<List<TableCard>> GetTableCardsAsync()
    {
        var tables = await _db.DiningTables.AsNoTracking().OrderBy(t => t.Code).ToListAsync();
        var sessions = await _db.DiningSessions.AsNoTracking()
            .Where(s => s.Status == SessionStatus.DangPhucVu || s.Status == SessionStatus.ChoThanhToan)
            .ToListAsync();
        var items = await ActiveItems().ToListAsync();
        var supports = await _db.SupportRequests.AsNoTracking()
            .Where(r => r.Status != SupportStatus.HoanTat).ToListAsync();

        return tables.Select(t =>
        {
            var s = sessions.FirstOrDefault(x => x.DiningTableId == t.Id);
            var its = s == null ? new List<OrderItem>() : items.Where(i => i.Order!.DiningSessionId == s.Id).ToList();
            return new TableCard
            {
                Table = t,
                Session = s,
                WaitingConfirm = its.Count(i => i.Status == OrderItemStatus.ChoXacNhan),
                ReadyToServe = its.Count(i => i.Status == OrderItemStatus.SanSangPhucVu),
                OpenRequests = (s == null ? 0 : supports.Count(r => r.DiningSessionId == s.Id))
                    + its.Count(i => i.HasIncident || i.CancelRequests.Any(c => c.Status == CancelRequestStatus.ChoDuyet)),
                Subtotal = its.Where(i => i.IsChargeable).Sum(i => i.LineTotal)
            };
        }).ToList();
    }

    public async Task<WaiterBoard> GetWaiterBoardAsync()
    {
        var items = await ActiveItems().OrderBy(i => i.Order!.CreatedAt).ThenBy(i => i.Id).ToListAsync();
        var board = new WaiterBoard
        {
            WaitingConfirm = items.Where(i => i.Status == OrderItemStatus.ChoXacNhan).ToList(),
            ReadyToServe = items.Where(i => i.Status == OrderItemStatus.SanSangPhucVu && !i.HasIncident)
                .OrderBy(i => i.ReadyAt).ToList(),
            Incidents = items.Where(i => i.HasIncident).ToList()
        };

        board.CancelRequests = await _db.CancelRequests.AsNoTracking()
            .Include(c => c.OrderItem).ThenInclude(i => i!.Order).ThenInclude(o => o!.DiningSession).ThenInclude(s => s!.DiningTable)
            .Where(c => c.Status == CancelRequestStatus.ChoDuyet)
            .OrderBy(c => c.CreatedAt).ToListAsync();

        board.SupportRequests = await _db.SupportRequests.AsNoTracking()
            .Include(r => r.DiningSession).ThenInclude(s => s!.DiningTable)
            .Where(r => r.Status != SupportStatus.HoanTat)
            .OrderBy(r => r.CreatedAt).ToListAsync();

        board.WaitingPayment = await _db.DiningSessions.AsNoTracking()
            .Include(s => s.DiningTable)
            .Where(s => s.Status == SessionStatus.ChoThanhToan)
            .OrderBy(s => s.StartedAt).ToListAsync();
        return board;
    }

    public async Task<KitchenBoard> GetKitchenBoardAsync()
    {
        var items = await ActiveItems()
            .Where(i => i.Status == OrderItemStatus.ChoCheBien || i.Status == OrderItemStatus.DangCheBien
                     || i.Status == OrderItemStatus.SanSangPhucVu)
            .Include(i => i.MenuItem)
            .ToListAsync();

        return new KitchenBoard
        {
            // mon xac nhan truoc lam truoc
            Waiting = items.Where(i => i.Status == OrderItemStatus.ChoCheBien).OrderBy(i => i.ConfirmedAt).ToList(),
            Cooking = items.Where(i => i.Status == OrderItemStatus.DangCheBien).OrderBy(i => i.ConfirmedAt).ToList(),
            Ready = items.Where(i => i.Status == OrderItemStatus.SanSangPhucVu).OrderBy(i => i.ReadyAt).ToList(),
            MenuItems = await _db.MenuItems.AsNoTracking().Include(m => m.Category)
                .Where(m => m.Status != MenuItemStatus.NgungBan)
                .OrderBy(m => m.Category!.DisplayOrder).ThenBy(m => m.Name).ToListAsync()
        };
    }

    public async Task<SessionDetail?> GetSessionDetailAsync(int sessionId)
    {
        var session = await _db.DiningSessions.AsNoTracking()
            .Include(s => s.DiningTable).Include(s => s.Invoice)
            .FirstOrDefaultAsync(s => s.Id == sessionId);
        if (session == null)
            return null;

        return new SessionDetail
        {
            Session = session,
            Orders = await _db.Orders.AsNoTracking()
                .Include(o => o.Items).ThenInclude(i => i.CancelRequests)
                .Where(o => o.DiningSessionId == sessionId)
                .OrderBy(o => o.CreatedAt).ToListAsync(),
            SupportRequests = await _db.SupportRequests.AsNoTracking()
                .Where(r => r.DiningSessionId == sessionId)
                .OrderByDescending(r => r.CreatedAt).ToListAsync(),
            Logs = await _db.ActivityLogs.AsNoTracking()
                .Where(l => l.DiningSessionId == sessionId)
                .OrderByDescending(l => l.At).ToListAsync(),
            Payment = await _payment.GetSummaryAsync(sessionId)
        };
    }

    public async Task<List<DiningSession>> GetSessionHistoryAsync(DateTime? date, int? tableId)
    {
        var q = _db.DiningSessions.AsNoTracking().Include(s => s.DiningTable).Include(s => s.Invoice)
            .Where(s => s.Status == SessionStatus.DaDong || s.Status == SessionStatus.DaHuy);
        if (date != null)
        {
            var d = date.Value.Date;
            var next = d.AddDays(1);
            q = q.Where(s => s.StartedAt >= d && s.StartedAt < next);
        }
        if (tableId != null)
            q = q.Where(s => s.DiningTableId == tableId);
        return await q.OrderByDescending(s => s.StartedAt).Take(200).ToListAsync();
    }
}

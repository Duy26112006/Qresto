using Microsoft.EntityFrameworkCore;
using Qresto.Data;
using Qresto.Helpers;
using Qresto.Models;

namespace Qresto.Services;

public class SupportService
{
    private readonly AppDbContext _db;
    private readonly IStaffNotifier _notifier;

    public SupportService(AppDbContext db, IStaffNotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    public async Task CreateAsync(DiningSession session, SupportType type, string? note, string guestKey)
    {
        if (note != null && note.Trim().Length > 200)
            throw new BusinessException(ErrorCodes.InvalidInput, "Ghi chú tối đa 200 ký tự.");

        await _db.InTransactionAsync(async () =>
        {
            // Yeu cau cung loai con mo thi khong tao them, tranh khach bam lien tuc
            bool conMo = await _db.SupportRequests.AnyAsync(r => r.DiningSessionId == session.Id
                && r.Type == type && r.Status != SupportStatus.HoanTat);
            if (conMo)
                throw new BusinessException(ErrorCodes.Conflict, "Yêu cầu trước vẫn đang được xử lý, nhân viên sẽ đến ngay.");

            _db.SupportRequests.Add(new SupportRequest
            {
                DiningSessionId = session.Id,
                Type = type,
                Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                CreatedAt = DateTime.Now
            });
            _db.AddLog("GoiHoTro", null, session.Id, reason: type.Text(), guestKey: guestKey);
            await _db.SaveChangesAsync();
        });

        await _notifier.NotifyAsync("ho-tro", session.DiningTableId);
    }

    public async Task AcceptAsync(int id, StaffActor actor) => await UpdateAsync(id, actor, SupportStatus.DaTiepNhan);

    public async Task CompleteAsync(int id, StaffActor actor) => await UpdateAsync(id, actor, SupportStatus.HoanTat);

    private async Task UpdateAsync(int id, StaffActor actor, SupportStatus newStatus)
    {
        if (!actor.IsWaiter)
            throw new BusinessException(ErrorCodes.NotAllowed, "Chỉ phục vụ hoặc quản lý xử lý yêu cầu hỗ trợ.");

        var req = await _db.SupportRequests.Include(r => r.DiningSession)
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy yêu cầu.");

        if (req.Status == SupportStatus.HoanTat)
            throw new BusinessException(ErrorCodes.Conflict, "Yêu cầu đã hoàn tất.");
        if (newStatus == SupportStatus.DaTiepNhan && req.Status != SupportStatus.DangMo)
            throw new BusinessException(ErrorCodes.Conflict, "Yêu cầu đã được tiếp nhận.");

        req.Status = newStatus;
        req.HandledById = actor.Id;
        if (newStatus == SupportStatus.DaTiepNhan)
            req.AcceptedAt = DateTime.Now;
        else
            req.CompletedAt = DateTime.Now;

        _db.AddLog(newStatus == SupportStatus.HoanTat ? "HoanTatHoTro" : "TiepNhanHoTro", actor, req.DiningSessionId,
            reason: req.Type.Text());
        await _db.SaveChangesAsync();
        await _notifier.NotifyAsync("ho-tro", req.DiningSession!.DiningTableId);
    }
}

using Microsoft.EntityFrameworkCore;
using Qresto.Helpers;
using Qresto.Models;
using Qresto.Services;

namespace Qresto.Tests;

public class XuLyMonTests : IDisposable
{
    private readonly TestDb _t = new();

    public void Dispose() => _t.Dispose();

    private async Task<(int sessionId, int itemA, int itemB)> HaiKhachGoiMon()
    {
        int sessionId, a, b;
        using (var s = _t.NewServices())
        {
            var r = await s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(null, 0, (_t.ComSuon, 1, 55000)), "khach-a");
            sessionId = r.SessionId;
            a = _t.ItemIdsOfOrder(r.OrderId).Single();
        }
        using (var s = _t.NewServices())
        {
            // khach B quet QR sau khi ban da co phien -> duoc cap quyen vao phien
            await s.Sessions.EnterTableAsync(_t.TableToken, "khach-b");
            var r = await s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(sessionId, 0, (_t.TraDao, 2, 30000)), "khach-b");
            b = _t.ItemIdsOfOrder(r.OrderId).Single();
        }
        return (sessionId, a, b);
    }

    [Fact]
    public async Task LuongChinh_XacNhan_CheBien_SanSang_DaPhucVu()
    {
        var (_, a, _) = await HaiKhachGoiMon();

        await _t.ServeAsync(a);

        var item = _t.Item(a);
        Assert.Equal(OrderItemStatus.DaPhucVu, item.Status);
        Assert.NotNull(item.ConfirmedAt);
        Assert.NotNull(item.ServedAt);
    }

    [Fact]
    public async Task TrongMotDon_MonNayXacNhan_MonKiaTuChoi()
    {
        int orderId;
        using (var s = _t.NewServices())
            orderId = (await s.Orders.SubmitAsync(_t.TableToken,
                TestDb.Request(null, 0, (_t.ComSuon, 1, 55000), (_t.TraDao, 1, 30000)), "khach-a")).OrderId;
        var ids = _t.ItemIdsOfOrder(orderId);

        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(ids[0], _t.Version(ids[0]), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.RejectAsync(ids[1], _t.Version(ids[1]), "Hết đào", TestDb.PhucVu);

        Assert.Equal(OrderItemStatus.ChoCheBien, _t.Item(ids[0]).Status);
        Assert.Equal(OrderItemStatus.BiTuChoi, _t.Item(ids[1]).Status);
        Assert.Equal("Hết đào", _t.Item(ids[1]).RejectReason);
    }

    [Fact]
    public async Task TuChoiKhongCoLyDo_BaoLoi()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        using var s = _t.NewServices();
        var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.RejectAsync(a, _t.Version(a), " ", TestDb.PhucVu));
        Assert.Equal(ErrorCodes.InvalidInput, ex.Code);
    }

    [Fact]
    public async Task BepKhongDuocXacNhanMon()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        using var s = _t.NewServices();
        var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.ConfirmAsync(a, _t.Version(a), TestDb.Bep));
        Assert.Equal(ErrorCodes.NotAllowed, ex.Code);
    }

    [Fact]
    public async Task BepKhongDuocXacNhanGiaoMon()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.StartCookingAsync(a, _t.Version(a), TestDb.Bep);
        using (var s = _t.NewServices()) await s.Items.MarkReadyAsync(a, _t.Version(a), TestDb.Bep);
        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.MarkServedAsync(a, _t.Version(a), TestDb.Bep));
            Assert.Equal(ErrorCodes.NotAllowed, ex.Code);
        }
    }

    [Fact]
    public async Task VersionCu_BaoDaBiNguoiKhacCapNhat()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        int v = _t.Version(a);
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, v, TestDb.PhucVu);
        using (var s = _t.NewServices())
        {
            // phuc vu 2 van dang nhin man hinh cu
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.RejectAsync(a, v, "trùng", TestDb.PhucVu2));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
        }
    }

    [Fact]
    public async Task KhachYeuCauHuyMonCuaNguoiKhac_BiTuChoi_VanXemDuocDanhSachChung()
    {
        var (sessionId, a, b) = await HaiKhachGoiMon();

        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                s.Items.CreateCancelRequestAsync(sessionId, a, "gọi nhầm", "khach-b"));
            Assert.Equal(ErrorCodes.NotAllowed, ex.Code);
        }

        using (var s = _t.NewServices())
        {
            var status = await s.Status.GetAsync(_t.TableToken, sessionId, 0, "khach-b");
            Assert.Equal(2, status.Items.Count);
            Assert.False(status.Items.Single(i => i.Id == a).CanRequestCancel);
            Assert.True(status.Items.Single(i => i.Id == b).CanRequestCancel);
        }
    }

    [Fact]
    public async Task YeuCauHuyChoDuyet_ChanXacNhan_DuyetThiThanhDaHuy()
    {
        var (sessionId, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices())
            await s.Items.CreateCancelRequestAsync(sessionId, a, "gọi nhầm", "khach-a");

        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
        }

        int reqId;
        using (var db = _t.NewContext())
            reqId = (await db.CancelRequests.SingleAsync()).Id;
        using (var s = _t.NewServices())
            await s.Items.HandleCancelRequestAsync(reqId, true, null, TestDb.PhucVu);

        Assert.Equal(OrderItemStatus.DaHuy, _t.Item(a).Status);
    }

    [Fact]
    public async Task KhongDuyetHuy_MonTiepTucXuLy()
    {
        var (sessionId, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices())
            await s.Items.CreateCancelRequestAsync(sessionId, a, "đổi ý", "khach-a");
        int reqId;
        using (var db = _t.NewContext())
            reqId = (await db.CancelRequests.SingleAsync()).Id;
        using (var s = _t.NewServices())
            await s.Items.HandleCancelRequestAsync(reqId, false, "Món đang làm", TestDb.PhucVu);

        using (var s = _t.NewServices())
            await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);
        Assert.Equal(OrderItemStatus.ChoCheBien, _t.Item(a).Status);
    }

    [Fact]
    public async Task KhachKhongDuocYeuCauHuyKhiMonDaCheBien()
    {
        var (sessionId, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.StartCookingAsync(a, _t.Version(a), TestDb.Bep);
        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                s.Items.CreateCancelRequestAsync(sessionId, a, "lâu quá", "khach-a"));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
        }
    }

    [Fact]
    public async Task MonDangCheBien_PhucVuKhongDuocHuy_QuanLyDuocHuy()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.StartCookingAsync(a, _t.Version(a), TestDb.Bep);

        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.CancelByStaffAsync(a, _t.Version(a), "khách đi", TestDb.PhucVu));
            Assert.Equal(ErrorCodes.NotAllowed, ex.Code);
        }
        using (var s = _t.NewServices())
            await s.Items.CancelByStaffAsync(a, _t.Version(a), "khách đi", TestDb.QuanLy);

        Assert.Equal(OrderItemStatus.DaHuy, _t.Item(a).Status);
    }

    [Fact]
    public async Task MonDaPhucVu_KhongHuyDuoc()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        await _t.ServeAsync(a);
        using var s = _t.NewServices();
        var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.CancelByStaffAsync(a, _t.Version(a), "x", TestDb.QuanLy));
        Assert.Equal(ErrorCodes.Conflict, ex.Code);
    }

    [Fact]
    public async Task BepBamNhamSanSang_HoanTacVeDangCheBien()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.StartCookingAsync(a, _t.Version(a), TestDb.Bep);
        using (var s = _t.NewServices()) await s.Items.MarkReadyAsync(a, _t.Version(a), TestDb.Bep);
        var confirmedAt = _t.Item(a).ConfirmedAt;

        using (var s = _t.NewServices()) await s.Items.UndoReadyAsync(a, _t.Version(a), "bấm nhầm bàn", TestDb.Bep);

        var item = _t.Item(a);
        Assert.Equal(OrderItemStatus.DangCheBien, item.Status);
        Assert.Equal(confirmedAt, item.ConfirmedAt); // khong reset dong ho cho

        using var log = _t.NewContext();
        Assert.True(await log.ActivityLogs.AnyAsync(l => l.OrderItemId == a && l.Action == "HoanTac" && l.Reason == "bấm nhầm bàn"));
    }

    [Fact]
    public async Task SuCo_ChanSanSang_GiaiQuyetXongThiLamTiep()
    {
        var (_, a, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.StartCookingAsync(a, _t.Version(a), TestDb.Bep);
        using (var s = _t.NewServices()) await s.Items.ReportIncidentAsync(a, _t.Version(a), "Hết sườn", TestDb.Bep);

        var item = _t.Item(a);
        Assert.True(item.HasIncident);
        Assert.Equal(OrderItemStatus.DangCheBien, item.Status); // giu trang thai hien tai

        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Items.MarkReadyAsync(a, _t.Version(a), TestDb.Bep));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
        }

        using (var s = _t.NewServices()) await s.Items.ResolveIncidentAsync(a, _t.Version(a), "Khách chịu chờ", TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.MarkReadyAsync(a, _t.Version(a), TestDb.Bep);
        Assert.Equal(OrderItemStatus.SanSangPhucVu, _t.Item(a).Status);
    }

    [Fact]
    public async Task GoiHoTro_KhongTaoTrungKhiYeuCauTruocConMo()
    {
        var (sessionId, _, _) = await HaiKhachGoiMon();
        using (var s = _t.NewServices())
        {
            var session = await s.Sessions.RequireGuestSessionAsync(_t.TableToken, sessionId, "khach-a");
            await s.Support.CreateAsync(session, SupportType.GoiNhanVien, null, "khach-a");
        }
        using (var s = _t.NewServices())
        {
            var session = await s.Sessions.RequireGuestSessionAsync(_t.TableToken, sessionId, "khach-b");
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Support.CreateAsync(session, SupportType.GoiNhanVien, null, "khach-b"));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
            // loai khac thi van tao duoc
            await s.Support.CreateAsync(session, SupportType.XinDungCu, "thêm chén", "khach-b");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Qresto.Helpers;
using Qresto.Models;
using Qresto.Services;

namespace Qresto.Tests;

public class ThanhToanTests : IDisposable
{
    private readonly TestDb _t = new();

    public void Dispose() => _t.Dispose();

    private async Task<(int sessionId, int itemA, int itemB)> BanCoHaiMon()
    {
        int sessionId, orderId;
        using (var s = _t.NewServices())
        {
            var r = await s.Orders.SubmitAsync(_t.TableToken,
                TestDb.Request(null, 0, (_t.ComSuon, 1, 55000), (_t.TraDao, 2, 30000)), "khach-a");
            sessionId = r.SessionId;
            orderId = r.OrderId;
        }
        var ids = _t.ItemIdsOfOrder(orderId);
        return (sessionId, ids[0], ids[1]);
    }

    [Fact]
    public async Task TamTinh_ChiCongDongDaXacNhan()
    {
        var (sessionId, a, _) = await BanCoHaiMon();
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(a, _t.Version(a), TestDb.PhucVu);

        using var sv = _t.NewServices();
        var sum = await sv.Payment.GetSummaryAsync(sessionId);
        Assert.Equal(55000, sum.Subtotal);
        Assert.Equal(60000, sum.PendingTotal);
    }

    [Fact]
    public async Task BatDauThanhToanKhiConMonChuaGiao_KhoaGoiThem_ChuaChoThuTien()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        await _t.ServeAsync(a);
        using (var s = _t.NewServices()) await s.Items.ConfirmAsync(b, _t.Version(b), TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.StartCookingAsync(b, _t.Version(b), TestDb.Bep);
        using (var s = _t.NewServices()) await s.Items.MarkReadyAsync(b, _t.Version(b), TestDb.Bep);

        using (var s = _t.NewServices()) await s.Payment.StartByStaffAsync(sessionId, TestDb.PhucVu);
        Assert.Equal(SessionStatus.ChoThanhToan, _t.Session(sessionId).Status);

        // khoa goi them cho ca ban
        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(sessionId, 0, (_t.GoiCuon, 1, 35000)), "khach-a"));
            Assert.Equal(ErrorCodes.SessionClosed, ex.Code);
        }

        // giao dien bao ly do, chua cho xac nhan
        using (var s = _t.NewServices())
        {
            var sum = await s.Payment.GetSummaryAsync(sessionId);
            Assert.False(sum.CanConfirm);
            Assert.Contains(sum.Blockers, x => x.Contains("chưa giao"));
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                s.Payment.ConfirmAsync(sessionId, sum.Subtotal, sum.PaymentVersion, PaymentMethod.TienMat, TestDb.PhucVu));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
        }

        // giao mon roi thu tien
        using (var s = _t.NewServices()) await s.Items.MarkServedAsync(b, _t.Version(b), TestDb.PhucVu);
        using (var s = _t.NewServices())
        {
            var sum = await s.Payment.GetSummaryAsync(sessionId);
            Assert.True(sum.CanConfirm);
            var inv = await s.Payment.ConfirmAsync(sessionId, sum.Subtotal, sum.PaymentVersion, PaymentMethod.TienMat, TestDb.PhucVu);
            Assert.Equal(115000, inv.Total);
        }
        Assert.Equal(SessionStatus.DaDong, _t.Session(sessionId).Status);
    }

    [Fact]
    public async Task KhachYeuCauThanhToan_ChoGoiThemThiNhanVienMoLai()
    {
        var (sessionId, _, _) = await BanCoHaiMon();
        using (var s = _t.NewServices())
        {
            var session = await s.Sessions.RequireGuestSessionAsync(_t.TableToken, sessionId, "khach-a");
            await s.Payment.RequestByGuestAsync(session, "khach-a");
        }
        Assert.Equal(SessionStatus.ChoThanhToan, _t.Session(sessionId).Status);

        using (var s = _t.NewServices()) await s.Sessions.ReopenForOrderingAsync(sessionId, TestDb.PhucVu);
        using (var s = _t.NewServices())
            await s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(sessionId, 0, (_t.GoiCuon, 1, 35000)), "khach-a");

        Assert.Equal(SessionStatus.DangPhucVu, _t.Session(sessionId).Status);
    }

    [Fact]
    public async Task TongTienHoacPhienBanThayDoi_KhongChoXacNhan()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        await _t.ServeAsync(a);
        using (var s = _t.NewServices()) await s.Items.RejectAsync(b, _t.Version(b), "hết", TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Payment.StartByStaffAsync(sessionId, TestDb.PhucVu);

        using var sv = _t.NewServices();
        var sum = await sv.Payment.GetSummaryAsync(sessionId);
        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            sv.Payment.ConfirmAsync(sessionId, sum.Subtotal, sum.PaymentVersion - 1, PaymentMethod.TienMat, TestDb.PhucVu));
        Assert.Equal(ErrorCodes.Conflict, ex.Code);
        Assert.Equal(SessionStatus.ChoThanhToan, _t.Session(sessionId).Status);
    }

    [Fact]
    public async Task HaiNhanVienCungXacNhan_ChiMotHoaDon()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        await _t.ServeAsync(a);
        await _t.ServeAsync(b);
        using (var s = _t.NewServices()) await s.Payment.StartByStaffAsync(sessionId, TestDb.PhucVu);

        int total, version;
        using (var s = _t.NewServices())
        {
            var sum = await s.Payment.GetSummaryAsync(sessionId);
            total = sum.Subtotal;
            version = sum.PaymentVersion;
        }

        using var s1 = _t.NewServices();
        using var s2 = _t.NewServices();
        var t1 = Try(() => s1.Payment.ConfirmAsync(sessionId, total, version, PaymentMethod.TienMat, TestDb.PhucVu));
        var t2 = Try(() => s2.Payment.ConfirmAsync(sessionId, total, version, PaymentMethod.ChuyenKhoan, TestDb.PhucVu2));
        var results = await Task.WhenAll(t1, t2);

        Assert.Equal(1, results.Count(ok => ok));
        using var db = _t.NewContext();
        var invoice = await db.Invoices.Include(i => i.Items).SingleAsync();
        Assert.Equal(115000, invoice.Total);
        Assert.Equal(2, invoice.Items.Count);
        Assert.Equal(SessionStatus.DaDong, _t.Session(sessionId).Status);
    }

    private static async Task<bool> Try(Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (BusinessException)
        {
            return false;
        }
    }

    [Fact]
    public async Task SauKhiDongPhien_TrangCuKhongGuiDuoc_QuetLaiThiTaoPhienMoi()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        await _t.ServeAsync(a);
        await _t.ServeAsync(b);
        using (var s = _t.NewServices()) await s.Payment.StartByStaffAsync(sessionId, TestDb.PhucVu);
        using (var s = _t.NewServices())
        {
            var sum = await s.Payment.GetSummaryAsync(sessionId);
            await s.Payment.ConfirmAsync(sessionId, sum.Subtotal, sum.PaymentVersion, PaymentMethod.TienMat, TestDb.PhucVu);
        }

        // trang cu cua khach A (dang giu sessionId cu)
        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(sessionId, 0, (_t.GoiCuon, 1, 35000)), "khach-a"));
            Assert.Equal(ErrorCodes.StaleSession, ex.Code);

            var st = await s.Status.GetAsync(_t.TableToken, sessionId, 0, "khach-a");
            Assert.True(st.Stale);
        }

        // trang mo luc ban con trong cua luot truoc (turn 0) cung khong duoc gui vao luot moi
        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(null, 0, (_t.GoiCuon, 1, 35000)), "khach-c"));
            Assert.Equal(ErrorCodes.StaleSession, ex.Code);
        }

        // khach moi quet lai QR -> turn moi, gui don dau tien tao phien moi
        using (var s = _t.NewServices())
        {
            var ctx = await s.Sessions.EnterTableAsync(_t.TableToken, "khach-moi");
            Assert.Null(ctx.ActiveSession);
            var r = await s.Orders.SubmitAsync(_t.TableToken, TestDb.Request(null, ctx.TurnVersion, (_t.GoiCuon, 1, 35000)), "khach-moi");
            Assert.NotEqual(sessionId, r.SessionId);
        }

        // quyen cua khach cu da bi thu hoi
        using (var s = _t.NewServices())
            Assert.False(await s.Sessions.HasAccessAsync(sessionId, "khach-a"));
    }

    [Fact]
    public async Task HuyPhienKhongThuTien_ChiKhiMoiMonDaHuyHoacTuChoi()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        using (var s = _t.NewServices()) await s.Items.RejectAsync(a, _t.Version(a), "hết", TestDb.PhucVu);

        using (var s = _t.NewServices())
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => s.Sessions.CancelSessionAsync(sessionId, "khách về", TestDb.PhucVu));
            Assert.Equal(ErrorCodes.Conflict, ex.Code);
        }

        using (var s = _t.NewServices()) await s.Items.CancelByStaffAsync(b, _t.Version(b), "khách về", TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Sessions.CancelSessionAsync(sessionId, "khách về", TestDb.PhucVu);

        Assert.Equal(SessionStatus.DaHuy, _t.Session(sessionId).Status);
        using var db = _t.NewContext();
        Assert.Equal(0, await db.Invoices.CountAsync());
    }

    [Fact]
    public async Task KhongDuocThuTienKhiChuaCoMonDaPhucVu()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        using (var s = _t.NewServices()) await s.Items.RejectAsync(a, _t.Version(a), "hết", TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Items.RejectAsync(b, _t.Version(b), "hết", TestDb.PhucVu);
        using (var s = _t.NewServices()) await s.Payment.StartByStaffAsync(sessionId, TestDb.PhucVu);

        using var sv = _t.NewServices();
        var sum = await sv.Payment.GetSummaryAsync(sessionId);
        Assert.False(sum.CanConfirm);
    }

    [Fact]
    public async Task DoanhThu_KhopHoaDon_SuaGiaSauKhongDoiHoaDon()
    {
        var (sessionId, a, b) = await BanCoHaiMon();
        await _t.ServeAsync(a);
        await _t.ServeAsync(b);
        using (var s = _t.NewServices()) await s.Payment.StartByStaffAsync(sessionId, TestDb.PhucVu);
        using (var s = _t.NewServices())
        {
            var sum = await s.Payment.GetSummaryAsync(sessionId);
            await s.Payment.ConfirmAsync(sessionId, sum.Subtotal, sum.PaymentVersion, PaymentMethod.TienMat, TestDb.PhucVu);
        }

        using (var s = _t.NewServices())
        {
            var m = await s.Menu.GetItemAsync(_t.TraDao);
            m!.Price = 45000;
            m.Name = "Trà đào cam sả";
            await s.Menu.SaveItemAsync(m);
        }

        using var sv = _t.NewServices();
        var report = await sv.Report.BuildAsync(DateTime.Today, DateTime.Today, "ngay");
        Assert.Equal(115000, report.TotalRevenue);
        Assert.Equal(1, report.TotalInvoices);
        var top = report.TopItems.First();
        Assert.Equal(2, top.Quantity);       // 2 tra dao
        Assert.Equal(60000, top.Revenue);    // van theo gia luc goi
    }
}

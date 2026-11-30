using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qresto.Helpers;
using Qresto.Services;

namespace Qresto.Controllers;

[Authorize(Roles = Roles.QuanLy)]
public class NhanVienController : StaffBaseController
{
    private readonly StaffAccountService _accounts;

    public NhanVienController(StaffAccountService accounts)
    {
        _accounts = accounts;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _accounts.GetAllAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Them(string userName, string fullName, string role, string password) =>
        RunAsync(() => _accounts.CreateAsync(userName, fullName, role, password), "Đã tạo tài khoản.", Url.Action(nameof(Index)));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Sua(string id, string fullName, string role) =>
        RunAsync(() => _accounts.UpdateAsync(id, fullName, role, Actor.Id), "Đã cập nhật tài khoản.", Url.Action(nameof(Index)));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Khoa(string id, bool active) =>
        RunAsync(() => _accounts.SetActiveAsync(id, active, Actor.Id),
            active ? "Đã mở khóa tài khoản." : "Đã khóa tài khoản.", Url.Action(nameof(Index)));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DatLaiMatKhau(string id, string password) =>
        RunAsync(() => _accounts.ResetPasswordAsync(id, password), "Đã đặt lại mật khẩu.", Url.Action(nameof(Index)));
}

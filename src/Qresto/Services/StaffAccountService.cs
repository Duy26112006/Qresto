using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Qresto.Helpers;
using Qresto.Models;

namespace Qresto.Services;

public class StaffAccountRow
{
    public AppUser User { get; set; } = null!;
    public string Role { get; set; } = "";
}

// Quan ly tao, sua, khoa tai khoan nhan vien. Khong xoa tai khoan da co lich su.
public class StaffAccountService
{
    private readonly UserManager<AppUser> _users;

    public StaffAccountService(UserManager<AppUser> users)
    {
        _users = users;
    }

    public async Task<List<StaffAccountRow>> GetAllAsync()
    {
        var list = await _users.Users.OrderBy(u => u.UserName).ToListAsync();
        var rows = new List<StaffAccountRow>();
        foreach (var u in list)
        {
            var roles = await _users.GetRolesAsync(u);
            rows.Add(new StaffAccountRow { User = u, Role = roles.FirstOrDefault() ?? "" });
        }
        return rows;
    }

    public async Task CreateAsync(string userName, string fullName, string role, string password)
    {
        CheckRole(role);
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(fullName))
            throw new BusinessException(ErrorCodes.InvalidInput, "Tên đăng nhập và họ tên không được để trống.");

        var user = new AppUser { UserName = userName.Trim(), FullName = fullName.Trim(), IsActive = true };
        var result = await _users.CreateAsync(user, password ?? "");
        ThrowIfFailed(result);
        ThrowIfFailed(await _users.AddToRoleAsync(user, role));
    }

    public async Task UpdateAsync(string id, string fullName, string role, string currentUserId)
    {
        CheckRole(role);
        var user = await _users.FindByIdAsync(id) ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy tài khoản.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new BusinessException(ErrorCodes.InvalidInput, "Họ tên không được để trống.");

        var oldRoles = await _users.GetRolesAsync(user);
        if (id == currentUserId && !role.Equals(Roles.QuanLy) && oldRoles.Contains(Roles.QuanLy))
            throw new BusinessException(ErrorCodes.NotAllowed, "Bạn không thể tự bỏ quyền quản lý của chính mình.");

        user.FullName = fullName.Trim();
        ThrowIfFailed(await _users.UpdateAsync(user));
        if (!oldRoles.SequenceEqual(new[] { role }))
        {
            ThrowIfFailed(await _users.RemoveFromRolesAsync(user, oldRoles));
            ThrowIfFailed(await _users.AddToRoleAsync(user, role));
            // doi vai tro thi buoc dang nhap lai
            await _users.UpdateSecurityStampAsync(user);
        }
    }

    public async Task SetActiveAsync(string id, bool active, string currentUserId)
    {
        if (id == currentUserId && !active)
            throw new BusinessException(ErrorCodes.NotAllowed, "Bạn không thể tự khóa tài khoản của mình.");
        var user = await _users.FindByIdAsync(id) ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy tài khoản.");
        user.IsActive = active;
        ThrowIfFailed(await _users.UpdateAsync(user));
        // khoa thi phien dang nhap cu het hieu luc
        await _users.UpdateSecurityStampAsync(user);
    }

    public async Task ResetPasswordAsync(string id, string newPassword)
    {
        var user = await _users.FindByIdAsync(id) ?? throw new BusinessException(ErrorCodes.NotFound, "Không tìm thấy tài khoản.");
        var token = await _users.GeneratePasswordResetTokenAsync(user);
        ThrowIfFailed(await _users.ResetPasswordAsync(user, token, newPassword ?? ""));
    }

    private static void CheckRole(string role)
    {
        if (!Roles.All.Contains(role))
            throw new BusinessException(ErrorCodes.InvalidInput, "Vai trò không hợp lệ.");
    }

    private static void ThrowIfFailed(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new BusinessException(ErrorCodes.InvalidInput,
                string.Join(" ", result.Errors.Select(e => TranslateError(e))));
    }

    private static string TranslateError(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" => "Tên đăng nhập đã tồn tại.",
        "PasswordTooShort" => "Mật khẩu phải có ít nhất 6 ký tự.",
        "PasswordRequiresDigit" => "Mật khẩu phải có ít nhất 1 chữ số.",
        "PasswordRequiresLower" => "Mật khẩu phải có ít nhất 1 chữ thường.",
        "InvalidUserName" => "Tên đăng nhập chỉ gồm chữ không dấu, số và dấu chấm/gạch dưới.",
        _ => e.Description
    };
}

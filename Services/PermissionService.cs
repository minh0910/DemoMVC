using System.ComponentModel;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;

namespace DemoMVC.Services
{
    // Một chức năng cần phân quyền = 1 action của 1 controller, khoá dạng "Student.Save"
    public class ChucNang
    {
        public string Controller { get; set; } = "";
        public string Action { get; set; } = "";
        public string TenHienThi { get; set; } = "";
        public string Key => PermissionService.Key(Controller, Action);
    }

    public class NhomChucNang
    {
        public string Controller { get; set; } = "";
        public string TenHienThi { get; set; } = "";
        public List<ChucNang> ChucNangs { get; set; } = new();
    }

    // =========================
    // Bài 14: phân quyền động
    // Quyền của mỗi role lưu ở bảng AspNetRoleClaims: ClaimType = "Permission", ClaimValue = "Controller.Action"
    // Danh sách controller/action được quét tự động, thêm controller mới không phải sửa code phân quyền
    // Role Admin có toàn quyền
    // =========================
    public class PermissionService
    {
        public const string ClaimType = "Permission";

        private static readonly Dictionary<string, string> TenAction = new()
        {
            ["Index"] = "Vào trang",
            ["List"] = "Xem danh sách, tìm kiếm",
            ["Details"] = "Xem chi tiết",
            ["Form"] = "Mở form thêm/sửa",
            ["Save"] = "Thêm, sửa",
            ["Delete"] = "Xoá",
            ["NextCode"] = "Xem trước mã sinh viên",
            ["Permissions"] = "Xem phân quyền",
            ["SavePermissions"] = "Lưu phân quyền",
            ["Template"] = "Tải file Excel mẫu",
            ["Upload"] = "Upload file, xem trước",
            ["Confirm"] = "Xác nhận nhập dữ liệu",
        };

        private readonly ApplicationDbContext _context;
        private readonly IActionDescriptorCollectionProvider _actionProvider;
        private HashSet<string>? _quyenCuaToi; // nhớ lại trong 1 request, tránh query nhiều lần

        public PermissionService(ApplicationDbContext context, IActionDescriptorCollectionProvider actionProvider)
        {
            _context = context;
            _actionProvider = actionProvider;
        }

        public static string Key(string controller, string action) => $"{controller}.{action}";

        public static bool IsAnonymous(ControllerActionDescriptor action)
            => action.EndpointMetadata.OfType<IAllowAnonymous>().Any();

        // Tất cả controller/action cần phân quyền (bỏ qua [AllowAnonymous])
        public List<NhomChucNang> GetAll()
        {
            return _actionProvider.ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>()
                .Where(a => !IsAnonymous(a))
                .GroupBy(a => a.ControllerName)
                .Select(g => new NhomChucNang
                {
                    Controller = g.Key,
                    TenHienThi = g.First().ControllerTypeInfo.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? g.Key,
                    ChucNangs = g.Select(a => a.ActionName).Distinct()
                        .Select(a => new ChucNang { Controller = g.Key, Action = a, TenHienThi = TenAction.GetValueOrDefault(a, a) })
                        .ToList()
                })
                .OrderBy(g => g.TenHienThi)
                .ToList();
        }

        public async Task<bool> HasPermissionAsync(ClaimsPrincipal user, string controller, string action)
        {
            if (user.Identity?.IsAuthenticated != true)
            {
                return false;
            }

            if (user.IsInRole(IdentityDataInitializer.AdminRole))
            {
                return true;
            }

            if (_quyenCuaToi == null)
            {
                var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
                var quyen = await (from rc in _context.RoleClaims
                                   join r in _context.Roles on rc.RoleId equals r.Id
                                   where rc.ClaimType == ClaimType && roles.Contains(r.Name!)
                                   select rc.ClaimValue!).ToListAsync();
                _quyenCuaToi = quyen.ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            return _quyenCuaToi.Contains(Key(controller, action));
        }
    }
}

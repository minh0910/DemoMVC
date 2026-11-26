using System.ComponentModel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Helpers;
using DemoMVC.Models;
using DemoMVC.ViewModels;

namespace DemoMVC.Controllers
{
    // Bài 14: danh sách tài khoản, gán role cho tài khoản
    [DisplayName("Quản lý người dùng")]
    public class UserController : AjaxCrudController
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public UserController(UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }


        // =========================
        // GET: User
        // =========================
        public IActionResult Index()
        {
            return View();
        }


        // =========================
        // GET: User/List (Ajax)
        // =========================
        public async Task<IActionResult> List(string? keyword, int page = 1, int pageSize = PaginatedList<object>.DefaultPageSize)
        {
            var users = _context.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var tuKhoa = keyword.Trim();
                users = users.Where(u => u.Email!.Contains(tuKhoa) || (u.FullName != null && u.FullName.Contains(tuKhoa)));
            }

            var query = users.OrderBy(u => u.Email).Select(u => new UserViewModel
            {
                Id = u.Id,
                Email = u.Email!,
                FullName = u.FullName,
                EmailConfirmed = u.EmailConfirmed,
                Roles = (from ur in _context.UserRoles
                         join r in _context.Roles on ur.RoleId equals r.Id
                         where ur.UserId == u.Id
                         orderby r.Name
                         select r.Name!).ToList()
            });

            return PartialView("_Table", await PaginatedList<UserViewModel>.CreateAsync(query, page, pageSize, keyword));
        }


        // =========================
        // GET: User/Form/{id} (Ajax) - form gán role
        // =========================
        public async Task<IActionResult> Form(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            ViewData["IsEdit"] = true;
            return PartialView("_Form", new UserRolesViewModel
            {
                Id = user.Id,
                Email = user.Email!,
                FullName = user.FullName,
                SelectedRoles = (await _userManager.GetRolesAsync(user)).ToList(),
                AllRoles = await _context.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync()
            });
        }


        // =========================
        // POST: User/Save (Ajax)
        // =========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(UserRolesViewModel input)
        {
            var user = await _userManager.FindByIdAsync(input.Id);
            if (user == null)
            {
                return JsonFail("Tài khoản không còn tồn tại");
            }

            var tatCaRole = await _context.Roles.Select(r => r.Name!).ToListAsync();
            var chon = input.SelectedRoles.Where(tatCaRole.Contains).Distinct().ToList();
            var hienTai = await _userManager.GetRolesAsync(user);

            // Không cho tự bỏ role Admin của mình (tránh hệ thống không còn ai quản trị)
            if (user.Id == _userManager.GetUserId(User)
                && hienTai.Contains(IdentityDataInitializer.AdminRole)
                && !chon.Contains(IdentityDataInitializer.AdminRole))
            {
                return JsonFail("Bạn không thể tự bỏ role Admin của chính mình");
            }

            await _userManager.RemoveFromRolesAsync(user, hienTai.Except(chon));
            await _userManager.AddToRolesAsync(user, chon.Except(hienTai));

            // Đổi SecurityStamp để cookie cũ của người đó được nạp lại role mới
            await _userManager.UpdateSecurityStampAsync(user);

            return JsonOk($"Đã cập nhật role của {user.Email}: {(chon.Count == 0 ? "không có role" : string.Join(", ", chon))}");
        }
    }
}

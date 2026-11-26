using System.ComponentModel;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Helpers;
using DemoMVC.Services;
using DemoMVC.ViewModels;

namespace DemoMVC.Controllers
{
    // Bài 14: CRUD role và phân quyền cho từng role
    [DisplayName("Quản lý role")]
    public class RoleController : AjaxCrudController
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;
        private readonly PermissionService _permissionService;

        public RoleController(RoleManager<IdentityRole> roleManager, ApplicationDbContext context, PermissionService permissionService)
        {
            _roleManager = roleManager;
            _context = context;
            _permissionService = permissionService;
        }


        // =========================
        // GET: Role
        // =========================
        public IActionResult Index()
        {
            return View();
        }


        // =========================
        // GET: Role/List (Ajax)
        // =========================
        public async Task<IActionResult> List(string? keyword, int page = 1, int pageSize = PaginatedList<object>.DefaultPageSize)
        {
            var roles = _context.Roles.AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var tuKhoa = keyword.Trim();
                roles = roles.Where(r => r.Name!.Contains(tuKhoa));
            }

            var query = roles.OrderBy(r => r.Name).Select(r => new RoleViewModel
            {
                Id = r.Id,
                Name = r.Name!,
                SoNguoiDung = _context.UserRoles.Count(ur => ur.RoleId == r.Id),
                SoQuyen = _context.RoleClaims.Count(rc => rc.RoleId == r.Id && rc.ClaimType == PermissionService.ClaimType)
            });

            return PartialView("_Table", await PaginatedList<RoleViewModel>.CreateAsync(query, page, pageSize, keyword));
        }


        // =========================
        // GET: Role/Form/{id?} (Ajax)
        // =========================
        public async Task<IActionResult> Form(string? id)
        {
            if (id == null)
            {
                return PartialView("_Form", new RoleViewModel());
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return NotFound();
            }

            ViewData["IsEdit"] = true;
            return PartialView("_Form", new RoleViewModel { Id = role.Id, Name = role.Name! });
        }


        // =========================
        // POST: Role/Save (Ajax)
        // =========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(RoleViewModel input)
        {
            var isEdit = !string.IsNullOrEmpty(input.Id);
            ViewData["IsEdit"] = isEdit;

            if (ModelState.IsValid
                && await _context.Roles.AnyAsync(r => r.NormalizedName == input.Name.ToUpper() && r.Id != input.Id))
            {
                ModelState.AddModelError(nameof(input.Name), "Tên role này đã có");
            }

            if (!ModelState.IsValid)
            {
                return FormWithErrors(input);
            }

            IdentityResult ketQua;
            if (!isEdit)
            {
                ketQua = await _roleManager.CreateAsync(new IdentityRole(input.Name));
            }
            else
            {
                var role = await _roleManager.FindByIdAsync(input.Id!);
                if (role == null)
                {
                    return JsonFail("Role không còn tồn tại");
                }

                if (role.Name == IdentityDataInitializer.AdminRole && role.Name != input.Name)
                {
                    return JsonFail("Không được đổi tên role Admin");
                }

                role.Name = input.Name;
                ketQua = await _roleManager.UpdateAsync(role);
            }

            if (!ketQua.Succeeded)
            {
                return JsonFail(string.Join(" ", ketQua.Errors.Select(e => e.Description)));
            }

            return JsonOk((isEdit ? "Đã cập nhật role " : "Đã thêm role ") + input.Name);
        }


        // =========================
        // POST: Role/Delete/{id} (Ajax)
        // =========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return JsonFail("Role không còn tồn tại");
            }

            if (role.Name == IdentityDataInitializer.AdminRole)
            {
                return JsonFail("Không được xoá role Admin");
            }

            if (await _context.UserRoles.AnyAsync(ur => ur.RoleId == id))
            {
                return JsonFail($"Không xoá được role {role.Name} vì vẫn còn người dùng thuộc role này");
            }

            await _roleManager.DeleteAsync(role); // AspNetRoleClaims của role bị xoá theo (cascade)
            return JsonOk("Đã xoá role " + role.Name);
        }


        // =========================
        // GET: Role/Permissions/{id} (Ajax) - bảng tích chọn quyền
        // =========================
        public async Task<IActionResult> Permissions(string id)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return NotFound();
            }

            ViewBag.Role = role;
            ViewBag.DaCap = (await _roleManager.GetClaimsAsync(role))
                .Where(c => c.Type == PermissionService.ClaimType)
                .Select(c => c.Value)
                .ToHashSet();

            return PartialView("_Permissions", _permissionService.GetAll());
        }


        // =========================
        // POST: Role/SavePermissions/{id} (Ajax)
        // =========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePermissions(string id, List<string> permissions)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return JsonFail("Role không còn tồn tại");
            }

            if (role.Name == IdentityDataInitializer.AdminRole)
            {
                return JsonFail("Role Admin luôn có toàn quyền, không cần phân quyền");
            }

            // Chỉ nhận các quyền có thật
            var hopLe = _permissionService.GetAll().SelectMany(g => g.ChucNangs).Select(c => c.Key).ToHashSet();
            var chon = permissions.Where(hopLe.Contains).ToHashSet();

            var hienTai = (await _roleManager.GetClaimsAsync(role)).Where(c => c.Type == PermissionService.ClaimType).ToList();

            foreach (var claim in hienTai.Where(c => !chon.Contains(c.Value)))
            {
                await _roleManager.RemoveClaimAsync(role, claim);
            }

            foreach (var key in chon.Where(k => hienTai.All(c => c.Value != k)))
            {
                await _roleManager.AddClaimAsync(role, new Claim(PermissionService.ClaimType, key));
            }

            return JsonOk($"Đã lưu {chon.Count} quyền cho role {role.Name}");
        }
    }
}

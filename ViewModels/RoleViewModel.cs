using System.ComponentModel.DataAnnotations;

namespace DemoMVC.ViewModels
{
    // Bài 14: form thêm/sửa role, đồng thời là 1 dòng của bảng role
    public class RoleViewModel
    {
        public string? Id { get; set; }

        [Display(Name = "Tên role")]
        [Required(ErrorMessage = "Vui lòng nhập tên role")]
        [StringLength(50, ErrorMessage = "Tên role tối đa 50 ký tự")]
        [RegularExpression("^[A-Za-z0-9_]+$", ErrorMessage = "Tên role chỉ gồm chữ không dấu, số và dấu _")]
        public string Name { get; set; } = "";

        public int SoNguoiDung { get; set; }
        public int SoQuyen { get; set; }
    }

    // Bài 14: 1 dòng của bảng người dùng
    public class UserViewModel
    {
        public string Id { get; set; } = "";
        public string Email { get; set; } = "";
        public string? FullName { get; set; }
        public bool EmailConfirmed { get; set; }
        public List<string> Roles { get; set; } = new();
    }

    // Bài 14: form gán role cho người dùng
    public class UserRolesViewModel
    {
        public string Id { get; set; } = "";
        public string Email { get; set; } = "";
        public string? FullName { get; set; }
        public List<string> SelectedRoles { get; set; } = new();
        public List<string> AllRoles { get; set; } = new();
    }
}

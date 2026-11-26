using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC.Controllers;

// Bài 14: trang bài học, ai cũng xem được (không cần phân quyền)

[AllowAnonymous]

public class MoiTruongController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC.Controllers;

// Bài 14: trang bài học, ai cũng xem được (không cần phân quyền)

[AllowAnonymous]

public class KienTrucController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using DemoMVC.Services;

namespace DemoMVC.Filters
{
    // =========================
    // Bài 14: filter đăng ký toàn cục, chạy trước MỌI action của MỌI controller
    //  - [AllowAnonymous]       → cho qua
    //  - chưa đăng nhập         → về trang đăng nhập
    //  - không có quyền         → 403 (Ajax trả JSON để hiện thông báo, trang thường về AccessDenied)
    // =========================
    public class DynamicPermissionFilter : IAsyncAuthorizationFilter
    {
        private readonly PermissionService _permissionService;

        public DynamicPermissionFilter(PermissionService permissionService)
        {
            _permissionService = permissionService;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            // Razor Pages của Identity không phải controller → bỏ qua
            if (context.ActionDescriptor is not ControllerActionDescriptor action || PermissionService.IsAnonymous(action))
            {
                return;
            }

            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated != true)
            {
                context.Result = new ChallengeResult();
                return;
            }

            if (await _permissionService.HasPermissionAsync(user, action.ControllerName, action.ActionName))
            {
                return;
            }

            if (context.HttpContext.Request.Headers.XRequestedWith == "XMLHttpRequest")
            {
                context.Result = new JsonResult(new { success = false, message = "Bạn không có quyền thực hiện chức năng này" })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
            }
            else
            {
                context.Result = new ForbidResult();
            }
        }
    }
}

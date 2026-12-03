namespace DemoMVC.Helpers
{
    // CSDL lưu giờ UTC (DateTime.UtcNow). Khi hiển thị đổi sang giờ Việt Nam (UTC+7, không có giờ mùa hè),
    // không dùng ToLocalTime() vì nó đổi theo múi giờ của máy chủ hosting, không phải giờ Việt Nam.
    public static class GioVietNam
    {
        // Giờ hiện tại ở Việt Nam, dùng thay DateTime.Now (DateTime.Now là giờ của máy chủ hosting)
        public static DateTime Now => DateTime.UtcNow.AddHours(7);

        public static DateTime ToGioVietNam(this DateTime utc)
            => DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(7);
    }
}

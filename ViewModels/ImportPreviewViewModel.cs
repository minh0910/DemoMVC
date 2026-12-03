using DemoMVC.Services.Excel;

namespace DemoMVC.ViewModels
{
    // Bài 15: dữ liệu trang xem trước trước khi xác nhận ghi
    public class ImportPreviewViewModel
    {
        public ExcelImporter Importer { get; set; } = null!;
        public string FileId { get; set; } = "";
        public string FileName { get; set; } = "";
        public List<ExcelRow> Rows { get; set; } = new();

        public int SoDongMoi => Rows.Count(r => r.IsValid && !r.Exists);
        public int SoDongTrung => Rows.Count(r => r.IsValid && r.Exists);
        public int SoDongLoi => Rows.Count(r => !r.IsValid);
    }
}

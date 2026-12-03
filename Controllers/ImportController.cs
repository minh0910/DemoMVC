using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using DemoMVC.Data;
using DemoMVC.Services.Excel;
using DemoMVC.ViewModels;

namespace DemoMVC.Controllers
{
    // =========================
    // Bài 15: nhập dữ liệu từ Excel
    // B1. chọn bảng, tải file mẫu, upload file
    // B2. xem trước: dòng mới / dòng đã có / dòng lỗi
    // B3. xác nhận Ghi bổ sung hoặc Ghi đè (chạy trong transaction, lỗi thì không lưu dòng nào)
    // =========================
    [DisplayName("Nhập Excel")]
    public class ImportController : Controller
    {
        private const long MaxSize = 5 * 1024 * 1024;

        private readonly ApplicationDbContext _context;
        private readonly IEnumerable<ExcelImporter> _importers;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ImportController> _logger;

        public ImportController(ApplicationDbContext context, IEnumerable<ExcelImporter> importers,
            IWebHostEnvironment env, ILogger<ImportController> logger)
        {
            _context = context;
            _importers = importers;
            _env = env;
            _logger = logger;
        }

        private ExcelImporter? GetImporter(string? table) => _importers.FirstOrDefault(i => i.Table == table);

        // File upload lưu tạm giữa bước xem trước và bước xác nhận
        private string TempFile(string id) => Path.Combine(_env.ContentRootPath, "App_Data", "Imports", id + ".xlsx");


        // =========================
        // GET: Import?table=Student
        // =========================
        public IActionResult Index(string? table)
        {
            ViewBag.TableList = new SelectList(_importers, nameof(ExcelImporter.Table), nameof(ExcelImporter.Title), table);
            return View(GetImporter(table));
        }


        // =========================
        // GET: Import/Template?table=Student - tải file mẫu
        // =========================
        public IActionResult Template(string table)
        {
            var importer = GetImporter(table);
            if (importer == null)
            {
                return NotFound();
            }

            return File(importer.CreateTemplate(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Mau_nhap_{importer.Table}.xlsx");
        }


        // =========================
        // POST: Import/Upload - đọc file, hiển thị xem trước
        // =========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxSize + 100_000)]
        public async Task<IActionResult> Upload(string table, IFormFile? file)
        {
            var importer = GetImporter(table);
            if (importer == null)
            {
                return NotFound();
            }

            if (file == null || file.Length == 0)
            {
                return Loi(table, "Vui lòng chọn file Excel");
            }
            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                return Loi(table, "Chỉ nhận file .xlsx");
            }
            if (file.Length > MaxSize)
            {
                return Loi(table, "File tối đa 5 MB");
            }

            var id = Guid.NewGuid().ToString("N");
            var path = TempFile(id);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using (var fs = System.IO.File.Create(path))
            {
                await file.CopyToAsync(fs);
            }

            var (rows, errors) = await ReadAndCheckAsync(importer, path);
            if (errors.Any())
            {
                System.IO.File.Delete(path);
                return Loi(table, string.Join(" ", errors));
            }

            return View("Preview", new ImportPreviewViewModel
            {
                Importer = importer,
                FileId = id,
                FileName = file.FileName,
                Rows = rows
            });
        }


        // =========================
        // POST: Import/Confirm - ghi dữ liệu theo chế độ đã chọn
        // =========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm(string table, string fileId, ImportMode mode)
        {
            var importer = GetImporter(table);
            if (importer == null)
            {
                return NotFound();
            }

            if (!Guid.TryParseExact(fileId, "N", out _) || !System.IO.File.Exists(TempFile(fileId)))
            {
                return Loi(table, "File tạm đã hết hạn, vui lòng upload lại");
            }

            var path = TempFile(fileId);
            // Đọc và kiểm tra lại vì dữ liệu trong CSDL có thể đã thay đổi từ lúc xem trước
            var (rows, errors) = await ReadAndCheckAsync(importer, path);
            int them = 0, capNhat = 0, boQua = 0, loi = rows.Count(r => !r.IsValid);

            if (!errors.Any())
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    foreach (var row in rows.Where(r => r.IsValid))
                    {
                        if (row.Exists && mode == ImportMode.Append)
                        {
                            boQua++;
                            continue;
                        }

                        if (await importer.SaveAsync(_context, row))
                        {
                            them++;
                        }
                        else
                        {
                            capNhat++;
                        }
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    System.IO.File.Delete(path);
                    _logger.LogError(ex, "Nhập Excel bảng {Table} thất bại", table);
                    return Loi(table, "Lỗi khi ghi dữ liệu, chưa có dòng nào được lưu: " + (ex.InnerException?.Message ?? ex.Message));
                }
            }

            System.IO.File.Delete(path);

            TempData["ThongBao"] = $"Đã nhập {importer.Title} ({(mode == ImportMode.Overwrite ? "ghi đè" : "ghi bổ sung")}): "
                + $"thêm {them}, cập nhật {capNhat}, bỏ qua {boQua} dòng trùng, {loi} dòng lỗi";
            return RedirectToAction(nameof(Index), new { table });
        }


        // Đọc file, kiểm tra từng dòng, đánh dấu dòng trùng khoá ngay trong file
        private async Task<(List<ExcelRow> rows, List<string> errors)> ReadAndCheckAsync(ExcelImporter importer, string path)
        {
            var errors = new List<string>();
            List<ExcelRow> rows;
            try
            {
                await using var fs = System.IO.File.OpenRead(path);
                rows = importer.Read(fs, errors);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không đọc được file Excel");
                errors.Add("Không đọc được file, hãy kiểm tra lại đúng file .xlsx chưa");
                return (new List<ExcelRow>(), errors);
            }

            var daGap = new Dictionary<string, int>();
            foreach (var row in rows)
            {
                await importer.CheckAsync(_context, row);
                if (row.Key == "")
                {
                    continue;
                }

                if (daGap.TryGetValue(row.Key, out var dong))
                {
                    row.Errors.Add($"Trùng với dòng {dong} trong file");
                }
                else
                {
                    daGap[row.Key] = row.RowNumber;
                }
            }

            return (rows, errors);
        }

        private IActionResult Loi(string table, string message)
        {
            TempData["Loi"] = message;
            return RedirectToAction(nameof(Index), new { table });
        }
    }
}

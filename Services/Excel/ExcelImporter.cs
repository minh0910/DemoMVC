using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ClosedXML.Excel;
using DemoMVC.Data;

namespace DemoMVC.Services.Excel
{
    // Bài 15: chế độ ghi khi dữ liệu trong file trùng khoá với dữ liệu đã có
    public enum ImportMode
    {
        Append,     // Ghi bổ sung: chỉ thêm dòng mới, dòng trùng bỏ qua
        Overwrite   // Ghi đè: thêm dòng mới, dòng trùng thì cập nhật theo file
    }

    // 1 cột trong file Excel
    public class ExcelColumn
    {
        public ExcelColumn(string header, string note, bool required = true, bool text = false)
        {
            Header = header;
            Note = note;
            Required = required;
            Text = text;
        }

        public string Header { get; }
        public string Note { get; }
        public bool Required { get; }
        public bool Text { get; }   // cột dạng chữ (giữ số 0 ở đầu, VD mã ngành 05)
    }

    // 1 dòng đọc từ file và kết quả kiểm tra
    public class ExcelRow
    {
        public int RowNumber { get; set; }
        public Dictionary<string, string?> Cells { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Errors { get; } = new();
        public string Key { get; set; } = "";     // khoá để phát hiện trùng
        public bool Exists { get; set; }          // trùng với dữ liệu trong CSDL
        public object? Entity { get; set; }

        public bool IsValid => Errors.Count == 0;

        public string? this[string header] =>
            Cells.TryGetValue(header, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
    }

    // =========================
    // Bài 15: lớp cha cho việc nhập Excel vào 1 bảng
    // Lớp con khai báo: các cột, cách kiểm tra 1 dòng (CheckAsync) và cách ghi 1 dòng (SaveAsync)
    // =========================
    public abstract class ExcelImporter
    {
        public abstract string Table { get; }        // tên controller/bảng, VD "Student"
        public abstract string Title { get; }        // VD "Sinh viên"
        public abstract string KeyNote { get; }      // giải thích khoá dùng để nhận biết dòng trùng
        public abstract ExcelColumn[] Columns { get; }

        public abstract Task CheckAsync(ApplicationDbContext db, ExcelRow row);

        // Trả về true = thêm mới, false = cập nhật
        public abstract Task<bool> SaveAsync(ApplicationDbContext db, ExcelRow row);


        // ---------- Đọc file ----------
        public List<ExcelRow> Read(Stream stream, List<string> errors)
        {
            var rows = new List<ExcelRow>();
            using var workbook = new XLWorkbook(stream);
            var sheet = workbook.Worksheets.First();
            var used = sheet.RangeUsed();
            if (used == null)
            {
                errors.Add("File Excel trống");
                return rows;
            }

            // Dòng đầu tiên là tiêu đề, tìm cột theo tên (không phân biệt hoa thường, thứ tự cột tuỳ ý)
            var headerRow = used.FirstRow().RowNumber();
            var viTri = new Dictionary<int, string>();
            foreach (var cell in sheet.Row(headerRow).CellsUsed())
            {
                var col = Columns.FirstOrDefault(c => c.Header.Equals(cell.GetString().Trim(), StringComparison.OrdinalIgnoreCase));
                if (col != null)
                {
                    viTri[cell.Address.ColumnNumber] = col.Header;
                }
            }

            var thieu = Columns.Where(c => c.Required && !viTri.ContainsValue(c.Header)).Select(c => c.Header).ToList();
            if (thieu.Any())
            {
                errors.Add("File thiếu cột: " + string.Join(", ", thieu) + ". Hãy tải file mẫu để xem đúng định dạng.");
                return rows;
            }

            for (var r = headerRow + 1; r <= used.LastRow().RowNumber(); r++)
            {
                var row = new ExcelRow { RowNumber = r };
                foreach (var item in viTri)
                {
                    row.Cells[item.Value] = ReadCell(sheet.Cell(r, item.Key));
                }

                if (row.Cells.Values.All(string.IsNullOrWhiteSpace))
                {
                    continue; // dòng trống
                }

                rows.Add(row);
            }

            if (!rows.Any())
            {
                errors.Add("File không có dòng dữ liệu nào");
            }

            return rows;
        }

        private static string? ReadCell(IXLCell cell)
        {
            if (cell.IsEmpty())
            {
                return null;
            }

            return cell.DataType switch
            {
                XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd"),
                XLDataType.Number => cell.GetDouble().ToString(CultureInfo.InvariantCulture),
                _ => cell.GetFormattedString()
            };
        }


        // ---------- Tạo file mẫu ----------
        public byte[] CreateTemplate()
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add(Title);
            for (var i = 0; i < Columns.Length; i++)
            {
                var col = Columns[i];
                var cell = sheet.Cell(1, i + 1);
                cell.Value = col.Header;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = col.Required ? XLColor.LightGreen : XLColor.LightGray;
                cell.CreateComment().AddText(col.Note);
                if (col.Text)
                {
                    sheet.Column(i + 1).Style.NumberFormat.Format = "@";
                }
                sheet.Column(i + 1).Width = Math.Max(15, col.Header.Length + 5);
            }
            sheet.SheetView.FreezeRows(1);

            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            return ms.ToArray();
        }


        // ---------- Hàm dùng chung cho lớp con ----------
        protected static string Text(ExcelRow row, string header, bool required = true)
        {
            var value = row[header];
            if (value == null && required)
            {
                row.Errors.Add($"\"{header}\" không được để trống");
            }
            return value ?? "";
        }

        // Excel hay đổi "05" thành số 5 → thêm lại số 0
        protected static string Code2(ExcelRow row, string header)
        {
            var value = Text(row, header);
            return value.Length == 1 && char.IsDigit(value[0]) ? "0" + value : value;
        }

        protected static int ToInt(ExcelRow row, string header)
        {
            var value = Text(row, header);
            if (value != "" && double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) && d == Math.Floor(d))
            {
                return (int)d;
            }
            if (value != "")
            {
                row.Errors.Add($"\"{header}\" phải là số nguyên");
            }
            return 0;
        }

        protected static decimal ToDecimal(ExcelRow row, string header)
        {
            var value = Text(row, header);
            if (value != "" && decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
            {
                return d;
            }
            if (value != "")
            {
                row.Errors.Add($"\"{header}\" phải là số");
            }
            return 0;
        }

        protected static DateTime? ToDate(ExcelRow row, string header, bool required = true)
        {
            var value = Text(row, header, required);
            string[] formats = { "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy" };
            if (value != "" && DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            {
                return d;
            }
            if (value != "")
            {
                row.Errors.Add($"\"{header}\" phải là ngày dạng dd/MM/yyyy");
            }
            return null;
        }

        // Kiểm tra DataAnnotations của model (Required, StringLength, Range...) giống khi nhập trên form
        protected static void Validate(object entity, ExcelRow row)
        {
            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(entity, new ValidationContext(entity), results, true))
            {
                foreach (var r in results)
                {
                    if (r.ErrorMessage != null && !row.Errors.Any(e => e.Contains(r.ErrorMessage)))
                    {
                        row.Errors.Add(r.ErrorMessage);
                    }
                }
            }
        }
    }
}

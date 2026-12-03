using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Models;

namespace DemoMVC.Services.Excel
{
    // =========================
    // Bài 15: nhập Excel cho từng bảng (Sản phẩm, Khoa, Ngành, Sinh viên)
    // Các bảng của Identity (AspNet...) không cho nhập. Hệ đào tạo là danh mục cố định nên không có bảng.
    // =========================

    public class ProductImporter : ExcelImporter
    {
        public override string Table => "Product";
        public override string Title => "Sản phẩm";
        public override string KeyNote => "Tên sản phẩm";
        public override ExcelColumn[] Columns => new[]
        {
            new ExcelColumn("Tên sản phẩm", "Tối đa 100 ký tự"),
            new ExcelColumn("Giá", "Số, VD 1500000")
        };

        public override async Task CheckAsync(ApplicationDbContext db, ExcelRow row)
        {
            var product = new Product { Name = Text(row, "Tên sản phẩm"), Price = ToDecimal(row, "Giá") };
            Validate(product, row);

            row.Entity = product;
            row.Key = product.Name.ToLower();
            row.Exists = await db.Products.AnyAsync(p => p.Name == product.Name);
        }

        public override async Task<bool> SaveAsync(ApplicationDbContext db, ExcelRow row)
        {
            var product = (Product)row.Entity!;
            var cu = await db.Products.FirstOrDefaultAsync(p => p.Name == product.Name);
            if (cu == null)
            {
                db.Products.Add(product);
                return true;
            }

            cu.Price = product.Price;
            return false;
        }
    }


    public class FacultyImporter : ExcelImporter
    {
        public override string Table => "Faculty";
        public override string Title => "Khoa";
        public override string KeyNote => "Mã khoa";
        public override ExcelColumn[] Columns => new[]
        {
            new ExcelColumn("Mã khoa", "Chữ không dấu và số, VD CNTT", text: true),
            new ExcelColumn("Tên khoa", "VD Khoa Công nghệ thông tin")
        };

        public override async Task CheckAsync(ApplicationDbContext db, ExcelRow row)
        {
            var faculty = new Faculty { FacultyCode = Text(row, "Mã khoa").ToUpper(), Name = Text(row, "Tên khoa") };
            Validate(faculty, row);

            row.Entity = faculty;
            row.Key = faculty.FacultyCode;
            row.Exists = await db.Faculties.AnyAsync(f => f.FacultyCode == faculty.FacultyCode);
        }

        public override async Task<bool> SaveAsync(ApplicationDbContext db, ExcelRow row)
        {
            var faculty = (Faculty)row.Entity!;
            var cu = await db.Faculties.FindAsync(faculty.FacultyCode);
            if (cu == null)
            {
                db.Faculties.Add(faculty);
                return true;
            }

            cu.Name = faculty.Name;
            return false;
        }
    }


    public class MajorImporter : ExcelImporter
    {
        public override string Table => "Major";
        public override string Title => "Ngành học";
        public override string KeyNote => "Mã ngành";
        public override ExcelColumn[] Columns => new[]
        {
            new ExcelColumn("Mã ngành", "2 chữ số, VD 05", text: true),
            new ExcelColumn("Tên ngành", "VD Công nghệ thông tin"),
            new ExcelColumn("Mã khoa", "Mã khoa đã có, VD CNTT", text: true)
        };

        public override async Task CheckAsync(ApplicationDbContext db, ExcelRow row)
        {
            var major = new Major
            {
                MajorCode = Code2(row, "Mã ngành"),
                Name = Text(row, "Tên ngành"),
                FacultyCode = Text(row, "Mã khoa").ToUpper()
            };
            Validate(major, row);

            if (major.FacultyCode != "" && !await db.Faculties.AnyAsync(f => f.FacultyCode == major.FacultyCode))
            {
                row.Errors.Add($"Không có khoa mã {major.FacultyCode}");
            }

            row.Entity = major;
            row.Key = major.MajorCode;

            var cu = await db.Majors.AsNoTracking().FirstOrDefaultAsync(m => m.MajorCode == major.MajorCode);
            row.Exists = cu != null;

            // Giống form Sửa ngành: ngành đã có sinh viên thì không được đổi khoa
            if (cu != null && cu.FacultyCode != major.FacultyCode
                && await db.Students.AnyAsync(s => s.MajorCode == major.MajorCode))
            {
                row.Errors.Add($"Ngành {major.MajorCode} đang thuộc khoa {cu.FacultyCode} và đã có sinh viên nên không đổi được khoa");
            }
        }

        public override async Task<bool> SaveAsync(ApplicationDbContext db, ExcelRow row)
        {
            var major = (Major)row.Entity!;
            var cu = await db.Majors.FindAsync(major.MajorCode);
            if (cu == null)
            {
                db.Majors.Add(major);
                return true;
            }

            cu.Name = major.Name;
            cu.FacultyCode = major.FacultyCode;
            return false;
        }
    }


    public class StudentImporter : ExcelImporter
    {
        private readonly StudentCodeGenerator _codeGenerator;

        public StudentImporter(StudentCodeGenerator codeGenerator)
        {
            _codeGenerator = codeGenerator;
        }

        public override string Table => "Student";
        public override string Title => "Sinh viên";
        public override string KeyNote => "Mã sinh viên (bỏ trống thì luôn thêm mới và tự sinh mã)";
        public override ExcelColumn[] Columns => new[]
        {
            new ExcelColumn("Mã sinh viên", "Bỏ trống để tự sinh mã. Nếu có: 10 chữ số, khớp năm + hệ + ngành", required: false, text: true),
            new ExcelColumn("Họ tên", "2 - 50 ký tự"),
            new ExcelColumn("Ngày sinh", "dd/MM/yyyy"),
            new ExcelColumn("Email", "Không bắt buộc", required: false),
            new ExcelColumn("Năm nhập học", "VD 2028"),
            new ExcelColumn("Hệ đào tạo", "21 = ĐH chính quy, 22 = Liên thông, 23 = Văn bằng 2", text: true),
            new ExcelColumn("Mã ngành", "Mã ngành đã có, VD 05", text: true)
        };

        public override async Task CheckAsync(ApplicationDbContext db, ExcelRow row)
        {
            var student = new Student
            {
                StudentCode = row["Mã sinh viên"] ?? "",
                FullName = Text(row, "Họ tên"),
                DateOfBirth = ToDate(row, "Ngày sinh"),
                Email = row["Email"],
                EnrollmentYear = ToInt(row, "Năm nhập học"),
                TrainingSystemCode = Code2(row, "Hệ đào tạo"),
                MajorCode = Code2(row, "Mã ngành")
            };

            if (student.TrainingSystemCode != "" && !TrainingSystems.IsValid(student.TrainingSystemCode))
            {
                row.Errors.Add($"Không có hệ đào tạo mã {student.TrainingSystemCode}");
            }

            // Khoa lấy theo ngành
            var major = student.MajorCode == "" ? null : await db.Majors.AsNoTracking().FirstOrDefaultAsync(m => m.MajorCode == student.MajorCode);
            if (student.MajorCode != "" && major == null)
            {
                row.Errors.Add($"Không có ngành mã {student.MajorCode}");
            }
            student.FacultyCode = major?.FacultyCode ?? "";

            if (student.StudentCode != "")
            {
                var prefix = StudentCodeGenerator.GetPrefix(student.EnrollmentYear, student.TrainingSystemCode, student.MajorCode);
                if (student.StudentCode.Length != 10 || !student.StudentCode.All(char.IsDigit) || !student.StudentCode.StartsWith(prefix))
                {
                    row.Errors.Add($"Mã sinh viên {student.StudentCode} sai, phải có dạng {prefix}xxxx");
                }
            }

            Validate(student, row);

            row.Entity = student;
            row.Key = student.StudentCode;
            row.Exists = student.StudentCode != "" && await db.Students.AnyAsync(s => s.StudentCode == student.StudentCode);
        }

        public override async Task<bool> SaveAsync(ApplicationDbContext db, ExcelRow row)
        {
            var student = (Student)row.Entity!;
            var cu = student.StudentCode == "" ? null : await db.Students.FindAsync(student.StudentCode);

            if (cu == null)
            {
                if (student.StudentCode == "")
                {
                    student.StudentCode = await _codeGenerator.GenerateAsync(student.EnrollmentYear, student.TrainingSystemCode, student.MajorCode)
                        ?? throw new InvalidOperationException("Đã hết số thứ tự cho năm, hệ, ngành này");
                }
                db.Students.Add(student);
                await db.SaveChangesAsync(); // lưu luôn để sinh viên sau lấy được số thứ tự tiếp theo
                return true;
            }

            // Ghi đè: chỉ cập nhật thông tin cá nhân (năm, hệ, ngành đã nằm trong mã sinh viên)
            cu.FullName = student.FullName;
            cu.DateOfBirth = student.DateOfBirth;
            cu.Email = student.Email;
            return false;
        }
    }
}

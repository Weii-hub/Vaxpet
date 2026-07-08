using System;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using WebTiemPet.Models;

namespace WebTiemPet.Controllers
{
    public class AdminController : Controller
    {
        private readonly PetVaccinationDBEntities db = new PetVaccinationDBEntities();

        // 1. TRANG TỔNG QUAN (OverviewReport) - Đồng bộ dữ liệu với Giao diện Admin
        public ActionResult OverviewReport()
        {
            var today = DateTime.Today;
            var next30Days = today.AddDays(30);

            // ── Khối Thống Kê Tổng Quan (Stat Cards) ────────────────────────
            ViewBag.Today = today;
            ViewBag.TotalPets = db.PETS.Count();
            ViewBag.VaccineStock = db.VACCINES.Count(); // Hoặc tổng số lượng liều nếu có cột Stock

            // Tính số ca tiêm trong ngày hôm nay từ VACCINATION_LOGS hoặc REMINDERS_SCHEDULE
            ViewBag.AppointmentsToday = db.VACCINATION_LOGS
                .Count(log => DbFunctions.TruncateTime(log.InjectionDate) == today);

            // ── Khối Danh Sách Thú Cưng Mới Cập Nhật ────────────────────────
            // Lấy ra 6 thú cưng mới nhất hệ thống
            ViewBag.Pets = db.PETS
                .OrderByDescending(p => p.PetID)
                .Take(6)
                .ToList();

            // ── Khối Lịch Tiêm Quá Hạn (Status = 'PENDING' và ScheduledDate < Today) ──
            ViewBag.OverdueReminders = db.REMINDERS_SCHEDULE
                .Include(r => r.PETS)
                .Include(r => r.VACCINES)
                .Where(r => r.Status == "PENDING" && DbFunctions.TruncateTime(r.ScheduledDate) < today)
                .OrderBy(r => r.ScheduledDate)
                .ToList();

            // Để hiển thị con số cảnh báo nhanh trên Stat Card (nếu cần)
            ViewBag.OverdueCount = db.REMINDERS_SCHEDULE
                .Count(r => r.Status == "PENDING" && DbFunctions.TruncateTime(r.ScheduledDate) < today);

            // ── Khối Lịch Tiêm Sắp Tới Trong 30 Ngày ────────────────────────
            ViewBag.UpcomingReminders = db.REMINDERS_SCHEDULE
                .Include(r => r.PETS)
                .Include(r => r.VACCINES)
                .Where(r => r.Status == "PENDING" &&
                            DbFunctions.TruncateTime(r.ScheduledDate) >= today &&
                            DbFunctions.TruncateTime(r.ScheduledDate) <= next30Days)
                .OrderBy(r => r.ScheduledDate)
                .ToList();

            return View();
        }

        // 2. TRANG QUẢN LÝ NGƯỜI DÙNG (UserManagement)
        public ActionResult UserManagement()
        {
            var userList = db.USERS.AsEnumerable().Select(u => new UserViewModel
            {
                Id = u.UserID.ToString(),
                FullName = u.FullName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                Role = u.ROLES != null ? u.ROLES.RoleName : "Customer",
                IsActive = u.Status == "Active"
            }).ToList();

            return View(userList);
        }

        // 3. TRANG QUẢN LÝ VẮC-XIN (VaccineManagement)
        public ActionResult VaccineManagement()
        {
            var vaccineList = db.VACCINES.Select(v => new VaccineViewModel
            {
                Id = v.VaccineID.ToString(),
                Name = v.VaccineName,
                Disease = v.DiseaseTarget,
                BatchNumber = v.Manufacturer ?? "Chưa rõ",
                ExpiryDate = DateTime.Now,
                Stock = 100
            }).ToList();

            return View(vaccineList);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // --- ViewModels dùng cho phân cấp dữ liệu sạch ---
    public class UserViewModel
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
    }

    public class VaccineViewModel
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Disease { get; set; }
        public string BatchNumber { get; set; }
        public DateTime ExpiryDate { get; set; }
        public int Stock { get; set; }
    }
}
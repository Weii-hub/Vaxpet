using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using WebTiemPet.Models;

namespace WebTiemPet.Controllers
{
    public class AdminController : Controller
    {
        private readonly PetVaccinationDBEntities db = new PetVaccinationDBEntities();

        #region 1. DASHBOARD

        public ActionResult OverviewReport()
        {
            var today = DateTime.Today;
            var logsList = db.VACCINATION_LOGS.ToList();
            var vaccinesList = db.VACCINES.ToList();

            var monthlyStats = new List<MonthlyVaccinationStat>();
            for (int i = 5; i >= 0; i--)
            {
                var targetMonth = today.AddMonths(-i);
                int count = logsList.Count(l => l.InjectionDate.Year == targetMonth.Year && l.InjectionDate.Month == targetMonth.Month);
                monthlyStats.Add(new MonthlyVaccinationStat
                {
                    MonthName = $"Tháng {targetMonth.Month}/{targetMonth.Year}",
                    CompletedCount = count
                });
            }

            var vaccineDistribution = logsList
                .GroupBy(l => l.VaccineID)
                .Select(g => new VaccineUsageStat
                {
                    VaccineName = vaccinesList.FirstOrDefault(v => v.VaccineID == g.Key)?.VaccineName ?? "Vắc-xin",
                    UsageCount = g.Count()
                })
                .OrderByDescending(v => v.UsageCount)
                .Take(5)
                .ToList();

            var model = new DashboardViewModel
            {
                TotalPets = db.PETS.Count(),
                TotalUsers = db.USERS.Count(),
                VaccineStock = db.VACCINES.Count(),
                AppointmentsToday = db.VACCINATION_LOGS.Count(log => DbFunctions.TruncateTime(log.InjectionDate) == today),

                OverdueReminders = db.REMINDERS_SCHEDULE
                    .Include(r => r.PETS).Include(r => r.VACCINES)
                    .Where(r => r.Status == "PENDING" && DbFunctions.TruncateTime(r.ScheduledDate) < today)
                    .OrderBy(r => r.ScheduledDate)
                    .Take(5)
                    .ToList(),

                MonthlyStats = monthlyStats,
                VaccineDistribution = vaccineDistribution
            };

            return View(model);
        }

        #endregion

        private void LogActivity(string actionType, string targetTable = null, int? targetId = null, string detail = null)
        {
            var currentUserId = Session["UserID"] as int?;
            if (!currentUserId.HasValue) return;

            db.ACTIVITY_LOGS.Add(new ACTIVITY_LOGS
            {
                UserID = currentUserId.Value,
                ActionType = actionType,
                TargetTable = targetTable,
                TargetID = targetId,
                Detail = detail,
                CreatedAt = DateTime.Now
            });
        }

        #region 2. QUẢN LÝ NGƯỜI DÙNG + PHÂN QUYỀN + XEM TÀI KHOẢN

        public ActionResult UserManagement()
        {
            ViewBag.Roles = db.ROLES.ToList();

            var userList = db.USERS.AsEnumerable().Select(u => new UserViewModel
            {
                Id = u.UserID,
                FullName = u.FullName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                RoleID = u.RoleID,
                Role = u.ROLES != null ? u.ROLES.RoleName : "Customer",
                IsActive = u.Status != null && u.Status.Trim().ToUpper() == "ACTIVE"
            }).ToList();

            return View(userList);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangeRole(int userId, int roleId)
        {
            var user = db.USERS.Find(userId);
            if (user == null)
            {
                if (Request.IsAjaxRequest())
                    return Json(new { success = false, message = "Không tìm thấy tài khoản." });

                TempData["ErrorMessage"] = "Không tìm thấy tài khoản.";
                return RedirectToAction("UserManagement");
            }

            int oldRoleId = user.RoleID;
            user.RoleID = roleId;

            // Nếu phân quyền thành Bác sĩ (RoleID = 2), tự động tạo bản ghi VET_PROFILES nếu chưa có
            if (roleId == 2)
            {
                var vetProfile = db.VET_PROFILES.FirstOrDefault(vp => vp.UserID == userId);
                if (vetProfile == null)
                {
                    vetProfile = new VET_PROFILES
                    {
                        UserID = userId,
                        FullName = user.FullName ?? "Bác sĩ thú y",
                        PhoneNumber = user.PhoneNumber ?? "",
                        ClinicName = "Phòng khám thú y",
                        LicenseNumber = "BS-" + userId + "-" + Guid.NewGuid().ToString().Substring(0, 4).ToUpper(),
                        ClinicAddress = "",
                        Specialization = "Đa khoa",
                        Address = "",
                        Bio = "",
                        AvatarUrl = "",
                        UpdatedAt = DateTime.Now
                    };
                    db.VET_PROFILES.Add(vetProfile);
                }
            }

            LogActivity("CHANGE_ROLE", "USERS", userId, $"Đổi RoleID {oldRoleId} -> {roleId}");
            db.SaveChanges();

            if (Request.IsAjaxRequest())
                return Json(new { success = true, message = "Cập nhật quyền thành công." });

            TempData["SuccessMessage"] = "Cập nhật quyền thành công!";
            return RedirectToAction("UserManagement");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ToggleStatus(int userId)
        {
            var user = db.USERS.Find(userId);
            if (user == null)
            {
                if (Request.IsAjaxRequest())
                    return Json(new { success = false, message = "Không tìm thấy tài khoản." });

                TempData["ErrorMessage"] = "Không tìm thấy tài khoản.";
                return RedirectToAction("UserManagement");
            }

            string oldStatus = user.Status;
            string newStatus = (oldStatus != null && oldStatus.Trim().ToUpper() == "ACTIVE") ? "INACTIVE" : "ACTIVE";
            user.Status = newStatus;

            LogActivity("TOGGLE_STATUS", "USERS", userId, $"{oldStatus} -> {newStatus}");
            db.SaveChanges();

            if (Request.IsAjaxRequest())
                return Json(new { success = true, newStatus = newStatus });

            TempData["SuccessMessage"] = $"Đã chuyển trạng thái tài khoản sang {newStatus}!";
            return RedirectToAction("UserManagement");
        }

        #endregion

        #region 3. QUẢN LÝ VẮC-XIN

        public ActionResult VaccineManagement()
        {
            var vaccineList = db.VACCINES.Select(v => new VaccineViewModel
            {
                Id = v.VaccineID,
                VaccineName = v.VaccineName,      // Đã sửa
                DiseaseTarget = v.DiseaseTarget,  // Đã sửa
                Manufacturer = v.Manufacturer,
                RecommendedInterval = v.RecommendedInterval,
                Status = v.Status
            }).ToList();

            return View(vaccineList);
        }

        [HttpGet]
        public ActionResult AddVaccine()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SaveVaccine(VaccineViewModel model)
        {
            VACCINES entity;
            bool isNew = model.Id <= 0;

            if (isNew)
            {
                entity = new VACCINES();
                db.VACCINES.Add(entity);
            }
            else
            {
                entity = db.VACCINES.Find(model.Id);
                if (entity == null)
                {
                    if (Request.IsAjaxRequest())
                        return Json(new { success = false, message = "Không tìm thấy vắc-xin" });
                    
                    TempData["ErrorMessage"] = "Không tìm thấy vắc-xin.";
                    return RedirectToAction("VaccineManagement");
                }
            }

            entity.VaccineName = model.VaccineName;
            entity.DiseaseTarget = model.DiseaseTarget;
            entity.Manufacturer = model.Manufacturer;
            entity.RecommendedInterval = model.RecommendedInterval;
            entity.Status = model.Status ?? "Active";

            db.SaveChanges();
            LogActivity(isNew ? "CREATE_VACCINE" : "UPDATE_VACCINE", "VACCINES", entity.VaccineID, entity.VaccineName);

            if (Request.IsAjaxRequest())
                return Json(new { success = true });

            TempData["SuccessMessage"] = isNew ? "Thêm vắc-xin mới thành công!" : "Cập nhật thông tin vắc-xin thành công!";
            return RedirectToAction("VaccineManagement");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(VaccineViewModel model)
        {
            return SaveVaccine(model);
        }
        #endregion

        #region 4. TRA CỨU HỒ SƠ THÚ CƯNG

        public ActionResult PetManagement(string keyword)
        {
            var query = db.PETS.Include(p => p.USERS).AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim().ToLower();
                query = query.Where(p =>
                    p.PetName.ToLower().Contains(kw) ||
                    (p.MicrochipID != null && p.MicrochipID.ToLower().Contains(kw)) ||
                    p.USERS.FullName.ToLower().Contains(kw));
            }

            var result = query.OrderByDescending(p => p.PetID).Select(p => new PetViewModel
            {
                PetID = p.PetID,
                PetName = p.PetName,
                Species = p.Species,
                Breed = p.Breed,
                Gender = p.Gender,
                DateOfBirth = p.DateOfBirth,
                MicrochipID = p.MicrochipID,
                OwnerName = p.USERS.FullName,
                OwnerPhone = p.USERS.PhoneNumber
            }).ToList();

            ViewBag.Keyword = keyword;
            return View(result);
        }

        public ActionResult PetDetails(int id)
        {
            var pet = db.PETS
                .Include(p => p.USERS)
                .Include(p => p.VACCINATION_LOGS.Select(v => v.VACCINES))
                .FirstOrDefault(p => p.PetID == id);

            if (pet == null) return HttpNotFound();
            return View(pet);
        }

        #endregion

        #region 5. XEM LỊCH SỬ TIÊM

        public ActionResult VaccinationHistory(int? petId, DateTime? fromDate, DateTime? toDate)
        {
            var query = db.VACCINATION_LOGS
                .Include(v => v.PETS.USERS)
                .Include(v => v.VACCINES)
                .Include(v => v.VET_PROFILES)
                .AsQueryable();

            if (petId.HasValue)
                query = query.Where(v => v.PetID == petId.Value);
            if (fromDate.HasValue)
                query = query.Where(v => DbFunctions.TruncateTime(v.InjectionDate) >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(v => DbFunctions.TruncateTime(v.InjectionDate) <= toDate.Value.Date);

            var result = query.OrderByDescending(v => v.InjectionDate).Select(v => new VaccinationLogViewModel
            {
                LogID = v.LogID,
                PetName = v.PETS.PetName,
                OwnerName = v.PETS.USERS.FullName,
                VaccineName = v.VACCINES.VaccineName,
                VetName = v.VET_PROFILES != null ? v.VET_PROFILES.FullName : "—",
                InjectionDate = v.InjectionDate,
                BatchNumber = v.BatchNumber,
                ReactionNote = v.ReactionNote
            }).ToList();

            return View(result);
        }
        #endregion
        public ActionResult VaccineForm(int? id)
        {
            var model = new VaccineViewModel();
            if (id.HasValue)
            {
                var v = db.VACCINES.Find(id);
                if (v != null)
                {
                    model = new VaccineViewModel
                    {
                        Id = v.VaccineID,
                        VaccineName = v.VaccineName,
                        DiseaseTarget = v.DiseaseTarget,
                        Manufacturer = v.Manufacturer,
                        RecommendedInterval = v.RecommendedInterval,
                        Status = v.Status
                    };
                }
            }
            return PartialView("_VaccineForm", model);
        }

        public ActionResult AdminProfile()
        {
            var currentUserId = Session["UserID"] as int?;
            if (!currentUserId.HasValue) return RedirectToAction("Login", "Account");

            var user = db.USERS.Find(currentUserId);
            var model = new UserViewModel
            {
                Id = user.UserID,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.ROLES?.RoleName
            };
            return View(model);
        }

        #region 5. NHẬT KÝ HOẠT ĐỘNG
        public ActionResult ActivityLogs(DateTime? fromDate, DateTime? toDate, string actionType)
        {
            var query = db.ACTIVITY_LOGS.Include(a => a.USERS).AsQueryable();

            if (fromDate.HasValue)
                query = query.Where(a => DbFunctions.TruncateTime(a.CreatedAt) >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(a => DbFunctions.TruncateTime(a.CreatedAt) <= toDate.Value.Date);
            if (!string.IsNullOrWhiteSpace(actionType))
                query = query.Where(a => a.ActionType == actionType);

            var result = query.OrderByDescending(a => a.CreatedAt)
                .Take(200)
                .Select(a => new ActivityLogViewModel
                {
                    LogID = a.LogID,
                    PerformedBy = a.USERS != null ? a.USERS.FullName : "System",
                    ActionType = a.ActionType,
                    TargetTable = a.TargetTable,
                    TargetID = a.TargetID,
                    Detail = a.Detail,
                    CreatedAt = a.CreatedAt
                }).ToList();

            ViewBag.ActionTypes = new[] { "LOGIN", "CHANGE_ROLE", "TOGGLE_STATUS", "CREATE_VACCINE", "UPDATE_VACCINE" };
            return View("ActivityLogs", result);
        }

        public ActionResult ActivityLog(DateTime? fromDate, DateTime? toDate, string actionType)
        {
            return ActivityLogs(fromDate, toDate, actionType);
        }
        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }


    public class UserViewModel
    {
        public int Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public int RoleID { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
    }

    public class VaccineViewModel
    {
        public int Id { get; set; }
        public string VaccineName { get; set; }      // Phải có dòng này
        public string DiseaseTarget { get; set; }          // Cần trùng với code dòng 119
        public string Manufacturer { get; set; }
        public int RecommendedInterval { get; set; }
        public string Status { get; set; }
    }

    public class PetViewModel
    {
        public int PetID { get; set; }
        public string PetName { get; set; }
        public string Species { get; set; }
        public string Breed { get; set; }
        public string Gender { get; set; }
        public DateTime DateOfBirth { get; set; }
        public string MicrochipID { get; set; }
        public string OwnerName { get; set; }
        public string OwnerPhone { get; set; }
    }

    public class VaccinationLogViewModel
    {
        public int LogID { get; set; }
        public string PetName { get; set; }
        public string OwnerName { get; set; }
        public string VaccineName { get; set; }
        public string VetName { get; set; }
        public DateTime InjectionDate { get; set; }
        public string BatchNumber { get; set; }
        public string ReactionNote { get; set; }
    }

    public class ActivityLogViewModel
    {
        public int LogID { get; set; }
        public string PerformedBy { get; set; }
        public string ActionType { get; set; }
        public string TargetTable { get; set; }
        public int? TargetID { get; set; }
        public string Detail { get; set; }
        public DateTime CreatedAt { get; set; }
    }
    public class MonthlyVaccinationStat
    {
        public string MonthName { get; set; }
        public int CompletedCount { get; set; }
    }

    public class VaccineUsageStat
    {
        public string VaccineName { get; set; }
        public int UsageCount { get; set; }
    }

    public class DashboardViewModel
    {
        public int TotalPets { get; set; }
        public int TotalUsers { get; set; }
        public int VaccineStock { get; set; }
        public int AppointmentsToday { get; set; }

        public List<REMINDERS_SCHEDULE> OverdueReminders { get; set; }
        public List<MonthlyVaccinationStat> MonthlyStats { get; set; }
        public List<VaccineUsageStat> VaccineDistribution { get; set; }
    }
}
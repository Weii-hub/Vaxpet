using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using WebTiemPet.Models;

namespace WebTiemPet.Controllers
{
    public class VetController : Controller
    {
        private readonly PetVaccinationDBEntities db = new PetVaccinationDBEntities();

        // Kiểm tra đăng nhập của Bác sĩ (RoleID = 2)
        private bool IsVetLoggedIn()
        {
            if (Session["UserID"] == null || Session["RoleID"] == null)
                return false;

            int roleId = Convert.ToInt32(Session["RoleID"]);
            return roleId == 2; // Khớp hoàn toàn với RoleID của tài khoản MON2 dưới database
        }

        private int GetVetID() => Convert.ToInt32(Session["UserID"] ?? 0);

        /// <summary>
        /// Kiểm tra và lấy VetID, throw exception nếu invalid
        /// </summary>
        private int GetValidatedVetID()
        {
            if (Session["UserID"] == null)
                throw new InvalidOperationException("Session UserID không tồn tại");

            int vetId = Convert.ToInt32(Session["UserID"]);
            if (vetId <= 0)
                throw new InvalidOperationException("VetID không hợp lệ");

            return vetId;
        }

        /// <summary>
        /// Trích xuất chi tiết lỗi từ DbEntityValidationException
        /// </summary>
        private string ExtractValidationErrors(System.Data.Entity.Validation.DbEntityValidationException dbEx)
        {
            var errorMessages = new List<string>();

            foreach (var entity in dbEx.EntityValidationErrors)
            {
                var entityTypeName = entity.Entry.Entity.GetType().Name;
                foreach (var error in entity.ValidationErrors)
                {
                    errorMessages.Add($"[{entityTypeName}] {error.PropertyName}: {error.ErrorMessage}");
                }
            }

            return string.Join(" | ", errorMessages);
        }

        /// <summary>
        /// Lấy full error message từ Exception bao gồm Inner Exception
        /// </summary>
        private string GetFullExceptionMessage(Exception ex)
        {
            var messages = new List<string>();
            Exception currentEx = ex;

            while (currentEx != null)
            {
                messages.Add($"[{currentEx.GetType().Name}] {currentEx.Message}");
                currentEx = currentEx.InnerException;
            }

            return string.Join(" → ", messages);
        }

        /// <summary>
        /// Kiểm tra tính hợp lệ của các tham số vaccination log
        /// </summary>
        private (bool isValid, string errorMessage) ValidateVaccinationLogInputs(int reminderScheduleId, int petId, int vaccineId, DateTime injectionDate)
        {
            if (reminderScheduleId <= 0)
                return (false, "❌ Mã lịch hẹn (ReminderID) không hợp lệ.");

            if (petId <= 0)
                return (false, "❌ Mã thú cưng (PetID) không hợp lệ.");

            if (vaccineId <= 0)
                return (false, "❌ Mã vaccine (VaccineID) không hợp lệ.");

            if (injectionDate == DateTime.MinValue)
                return (false, "❌ Ngày tiêm chưa được chọn.");

            if (injectionDate > DateTime.Now)
                return (false, "❌ Ngày tiêm không hợp lệ. Ngày tiêm phải tối đa là hôm nay.");

            if (injectionDate < DateTime.Now.AddYears(-10))
                return (false, "❌ Ngày tiêm quá cũ (>10 năm). Vui lòng kiểm tra lại.");

            return (true, "");
        }

        /// <summary>
        /// Lấy hoặc tạo hồ sơ VET_PROFILES cho bác sĩ dựa theo UserID (từ USERS)
        /// </summary>
        private VET_PROFILES GetOrCreateVetProfile(int userId)
        {
            if (userId <= 0) return null;

            var vetProfile = db.VET_PROFILES.FirstOrDefault(vp => vp.UserID == userId);
            if (vetProfile == null)
            {
                var user = db.USERS.Find(userId);
                if (user == null) return null;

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
                db.SaveChanges();
            }

            return vetProfile;
        }

        /// <summary>
        /// Kiểm tra tồn tại của Foreign Key records
        /// </summary>
        private (bool exists, string missingEntity) VerifyForeignKeyRecords(int petId, int vaccineId, int vetProfileId)
        {
            if (!db.PETS.Any(p => p.PetID == petId))
                return (false, $"Thú cưng (ID: {petId})");

            if (!db.VACCINES.Any(v => v.VaccineID == vaccineId))
                return (false, $"Vaccine (ID: {vaccineId})");

            // ⚠️ CRITICAL: FK_LOGS_VETS references VET_PROFILES.VetID, NOT USERS.UserID
            if (!db.VET_PROFILES.Any(vp => vp.VetID == vetProfileId))
                return (false, $"Hồ sơ bác sĩ (VetID: {vetProfileId}) - Bác sĩ chưa hoàn thành hồ sơ cá nhân");

            return (true, "");
        }

        /// <summary>
        /// Đảm bảo VET_PROFILES record tồn tại theo UserID, nếu không thì tạo mới
        /// </summary>
        private bool EnsureVetProfileExists(int userId)
        {
            var profile = GetOrCreateVetProfile(userId);
            return profile != null;
        }

        // ══════════════════════════════════════════════
        // 1. DUYỆT LỊCH HẸN DO DÂN TỰ ĐẶT (AWAITING_CONFIRM)
        // GET: /Vet/ApproveSchedules
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult ApproveSchedules()
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            var awaitingSchedules = db.REMINDERS_SCHEDULE
                                      .Include("PETS")
                                      .Include("VACCINES")
                                      .Where(r => r.Status.Trim().ToUpper() == "AWAITING_CONFIRM")
                                      .OrderBy(r => r.ScheduledDate)
                                      .ToList();

            return View(awaitingSchedules);
        }

        // POST: /Vet/ProcessScheduleApproval
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ProcessScheduleApproval(int reminderId, string actionType)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            var schedule = db.REMINDERS_SCHEDULE.Find(reminderId);
            if (schedule == null) return HttpNotFound();

            try
            {
                if (actionType == "APPROVE")
                {
                    schedule.Status = "PENDING";
                    TempData["SuccessMessage"] = "Đã phê duyệt lịch hẹn tiêm phòng thành công!";
                }
                else if (actionType == "REJECT")
                {
                    schedule.Status = "REJECTED";
                    TempData["SuccessMessage"] = "Đã từ chối yêu cầu đặt lịch hẹn!";
                }

                db.Entry(schedule).State = EntityState.Modified;
                db.SaveChanges();
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Xử lý phê duyệt lịch hẹn thất bại: " + ex.Message;
            }

            return RedirectToAction("ApproveSchedules");
        }


        [HttpGet]
        public ActionResult ScheduleList(string searchPetName, DateTime? startDate, DateTime? endDate, string status)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            // Tự động dọn dẹp các bản ghi REMINDERS_SCHEDULE tương lai bị chuyển nhầm thành COMPLETED do trùng lặp trước đó
            var todayPlus60 = DateTime.Today.AddDays(60);
            var invalidFutureCompletedSchedules = db.REMINDERS_SCHEDULE
                .Where(r => r.ScheduledDate > todayPlus60)
                .ToList()
                .Where(r => r.Status != null && r.Status.Trim().ToUpper() == "COMPLETED")
                .ToList();

            if (invalidFutureCompletedSchedules.Any())
            {
                db.REMINDERS_SCHEDULE.RemoveRange(invalidFutureCompletedSchedules);
                db.SaveChanges();
            }

            var query = db.REMINDERS_SCHEDULE
                          .Include("PETS")
                          .Include("PETS.USERS")
                          .Include("VACCINES")
                          .AsQueryable();

            // Lọc theo trạng thái nếu có
            if (!string.IsNullOrWhiteSpace(status) && status.Trim().ToUpper() != "ALL")
            {
                string cleanStatus = status.Trim().ToUpper();
                query = query.Where(r => r.Status.Trim().ToUpper() == cleanStatus);
            }
            else
            {
                query = query.Where(r => r.Status.Trim().ToUpper() == "PENDING" || 
                                         r.Status.Trim().ToUpper() == "COMPLETED" ||
                                         r.Status.Trim().ToUpper() == "AWAITING_CONFIRM");
            }

            if (startDate.HasValue) query = query.Where(r => r.ScheduledDate >= startDate.Value);
            if (endDate.HasValue) query = query.Where(r => r.ScheduledDate <= endDate.Value);
            if (!string.IsNullOrWhiteSpace(searchPetName))
            {
                string cleanQuery = searchPetName.Trim().ToLower();
                query = query.Where(r => r.PETS.PetName.ToLower().Contains(cleanQuery) || 
                                         (r.PETS.USERS != null && r.PETS.USERS.FullName.ToLower().Contains(cleanQuery)));
            }

            var result = query.OrderByDescending(r => r.ScheduledDate).ToList();

            // Lấy nhật ký tiêm chủng đi kèm thông tin bác sĩ để hiển thị chi tiết khi đã tiêm
            var logs = db.VACCINATION_LOGS
                         .Include("VET_PROFILES")
                         .Include("VET_PROFILES.USERS")
                         .ToList();

            var logDict = new Dictionary<string, VACCINATION_LOGS>();
            foreach (var l in logs.OrderByDescending(x => x.InjectionDate).ThenByDescending(x => x.LogID))
            {
                string key = $"{l.PetID}_{l.VaccineID}";
                if (!logDict.ContainsKey(key))
                {
                    logDict[key] = l;
                }
            }

            ViewBag.LogDict = logDict;
            ViewBag.CurrentStatus = string.IsNullOrWhiteSpace(status) ? "ALL" : status.Trim().ToUpper();
            ViewBag.SearchPetName = searchPetName;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");

            return View(result);
        }


      
     

        // ══════════════════════════════════════════════
        // 5. HỒ SƠ BÁC SĨ (giống UX trang Profile của Customer)
        // GET: /Vet/Profile
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult Profile()
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            int userId = GetVetID();

            var user = db.USERS.Include("VET_PROFILES").FirstOrDefault(u => u.UserID == userId);
            if (user == null) return HttpNotFound();

            var profile = user.VET_PROFILES.FirstOrDefault();

            if (profile == null)
            {
                profile = new VET_PROFILES
                {
                    UserID = user.UserID,
                    FullName = user.FullName,
                    PhoneNumber = user.PhoneNumber,
                    USERS = user
                };
            }
            else
            {
                profile.USERS = user;
            }

            // ★ THÊM DÒNG NÀY: đồng bộ session mỗi lần vào trang Profile
            Session["FullName"] = user.FullName;
            Session["AvatarUrl"] = profile.AvatarUrl ?? "";
            if (profile.VetID > 0)
            {
                Session["VetID"] = profile.VetID;
            }

            return View(profile);
        }

        // POST: /Vet/Profile
        // Nhận trực tiếp VET_PROFILES để khớp đúng với Model của View (tránh lệch dữ liệu Avatar/Bio/PhoneNumber...)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Profile(VET_PROFILES model)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            int userId = GetVetID();

            var currentUser = db.USERS.Include("VET_PROFILES").FirstOrDefault(u => u.UserID == userId);
            if (currentUser == null) return HttpNotFound();

            try
            {
                // 1. Đồng bộ Họ tên & SĐT lên bảng USERS (dùng chung cho Sidebar/Session)
                currentUser.FullName = model.FullName;
                currentUser.PhoneNumber = model.PhoneNumber;

                // 2. Cập nhật hoặc khởi tạo VET_PROFILES
                var vetProfile = currentUser.VET_PROFILES.FirstOrDefault();
                if (vetProfile == null)
                {
                    vetProfile = new VET_PROFILES 
                    { 
                        UserID = userId
                    };
                    db.VET_PROFILES.Add(vetProfile);
                }

                vetProfile.FullName = model.FullName;
                vetProfile.PhoneNumber = model.PhoneNumber;
                vetProfile.ClinicName = model.ClinicName;
                vetProfile.LicenseNumber = model.LicenseNumber;
                vetProfile.ClinicAddress = model.ClinicAddress;
                vetProfile.Specialization = model.Specialization;
                vetProfile.Address = model.Address;
                vetProfile.Bio = model.Bio;
                vetProfile.AvatarUrl = model.AvatarUrl;
                vetProfile.ExperienceYears = model.ExperienceYears;
                vetProfile.LicenseDate = model.LicenseDate;
                vetProfile.Description = model.Description;
                vetProfile.UpdatedAt = DateTime.Now;

                db.SaveChanges();

                Session["VetID"] = vetProfile.VetID;
                Session["FullName"] = currentUser.FullName;
                Session["AvatarUrl"] = vetProfile.AvatarUrl ?? "";

                TempData["SuccessMessage"] = "Cập nhật hồ sơ thành công!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Lỗi lưu dữ liệu: " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message);
            }

            return RedirectToAction("Profile");
        }

      

        // POST: /Vet/ChangePassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            int userId = GetVetID();
            var user = db.USERS.Find(userId);

            if (user != null)
            {
                // Hash current password to compare with stored hash
                string hashedCurrentPassword = HashPassword(currentPassword);

                if (user.PasswordHash == hashedCurrentPassword)
                {
                    if (newPassword == confirmPassword)
                    {
                        user.PasswordHash = HashPassword(newPassword);
                        db.SaveChanges();
                        TempData["PasswordSuccess"] = "Đổi mật khẩu thành công!";
                    }
                    else
                    {
                        TempData["PasswordError"] = "Mật khẩu xác nhận không khớp.";
                    }
                }
                else
                {
                    TempData["PasswordError"] = "Mật khẩu hiện tại không chính xác.";
                }
            }
            else
            {
                TempData["PasswordError"] = "Không tìm thấy người dùng.";
            }

            return RedirectToAction("Profile");
        }

        /// <summary>
        /// Hash password using SHA256 (same as AccountController)
        /// </summary>
        private static string HashPassword(string password)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(bytes);
            }
        }
        // ══════════════════════════════════════════════
        // 3. TRA CỨU HỒ SƠ THÚ CƯNG TẠI QUẦY KHÁM
        // GET: /Vet/SearchPet
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult SearchPet(string query, string species)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            var petsQuery = db.PETS.Include("USERS").AsQueryable();

            if (!string.IsNullOrWhiteSpace(query))
            {
                string cleanQuery = query.Trim();
                petsQuery = petsQuery.Where(p =>
                    p.PetName.Contains(cleanQuery) ||
                    p.MicrochipID.Contains(cleanQuery) ||
                    p.USERS.FullName.Contains(cleanQuery));
            }

            if (!string.IsNullOrWhiteSpace(species) && species != "all")
            {
                if (species == "dog")
                    petsQuery = petsQuery.Where(p => p.Species == "Chó");
                else if (species == "cat")
                    petsQuery = petsQuery.Where(p => p.Species == "Mèo");
                else if (species == "other")
                    petsQuery = petsQuery.Where(p => p.Species != "Chó" && p.Species != "Mèo");
            }

            var result = petsQuery.OrderBy(p => p.PetName).ToList();

            ViewBag.CurrentQuery = query;
            ViewBag.CurrentSpecies = string.IsNullOrWhiteSpace(species) ? "all" : species;
            ViewBag.TotalCount = result.Count;

            return View(result);
        }

        // ══════════════════════════════════════════════
        // TRA CỨU VACCINE — có lọc theo trạng thái
        // GET: /Vet/SearchVaccine
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult SearchVaccine(string query, string status)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            var vaccinesQuery = db.VACCINES.AsQueryable();

            // Tìm kiếm thông minh
            if (!string.IsNullOrWhiteSpace(query))
            {
                string cleanQuery = query.Trim().ToLower();
                vaccinesQuery = vaccinesQuery.Where(v =>
                    v.VaccineName.ToLower().Contains(cleanQuery) ||
                    v.DiseaseTarget.ToLower().Contains(cleanQuery) ||
                    v.Manufacturer.ToLower().Contains(cleanQuery));
            }

            // Lọc trạng thái
            if (!string.IsNullOrWhiteSpace(status) && status != "all")
            {
                vaccinesQuery = vaccinesQuery.Where(v => v.Status.Trim() == status.Trim());
            }

            var result = vaccinesQuery.OrderBy(v => v.VaccineName).ToList();

            ViewBag.CurrentQuery = query;
            ViewBag.CurrentStatus = string.IsNullOrWhiteSpace(status) ? "all" : status;
            ViewBag.TotalCount = result.Count;
            // Lấy danh sách trạng thái duy nhất, loại bỏ null
            ViewBag.StatusOptions = db.VACCINES
                .Where(v => v.Status != null)
                .Select(v => v.Status.Trim())
                .Distinct()
                .ToList();

            return View(result);
        }
        [HttpGet]
        public ActionResult PetMedicalHistory(int id)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            // Nạp đầy đủ thông tin Pet, Lịch sử tiêm và Vaccine tương ứng
            var pet = db.PETS
                        .Include("VACCINATION_LOGS")
                        .Include("VACCINATION_LOGS.VACCINES")
                        .Include("USERS")
                        .FirstOrDefault(p => p.PetID == id);

            if (pet == null) return HttpNotFound();

            return View(pet);
        }
        public REMINDERS_SCHEDULE CheckForConflictingReminder(int petId, int vaccineId)
        {
            // Dùng 'db' thay vì '_context'
            return db.REMINDERS_SCHEDULE
                .FirstOrDefault(r => r.PetID == petId
                                  && r.VaccineID == vaccineId
                                  && r.Status == "PENDING"
                                  && r.ScheduledDate >= DateTime.Today);
        }
        [HttpGet]
        public JsonResult CheckConflict(int petId, int vaccineId)
        {
            var conflict = CheckForConflictingReminder(petId, vaccineId);
            if (conflict != null)
            {
                return Json(new
                {
                    hasConflict = true,
                    message = $"⚠️ Cảnh báo: Đã có lịch hẹn tiêm [{conflict.VACCINES.VaccineName}] vào ngày {conflict.ScheduledDate:dd/MM/yyyy}.",
                    reminderId = conflict.ReminderID
                }, JsonRequestBehavior.AllowGet);
            }
            return Json(new { hasConflict = false }, JsonRequestBehavior.AllowGet);
        }
 
        [HttpGet]
        public ActionResult VaccinationLog(int id) // id là ReminderID
        {
            var schedule = db.REMINDERS_SCHEDULE
                             .Include("PETS")
                             .Include("VACCINES")
                             .FirstOrDefault(r => r.ReminderID == id);

            if (schedule == null) return HttpNotFound();

            // Kiểm tra xung đột như đã thống nhất
            var conflict = db.REMINDERS_SCHEDULE
                .FirstOrDefault(r => r.PetID == schedule.PetID
                                  && r.VaccineID == schedule.VaccineID
                                  && r.Status == "PENDING"
                                  && r.ReminderID != id); // Loại trừ chính nó

            if (conflict != null)
            {
                ViewBag.Warning = $"⚠️ Cảnh báo: Tồn tại lịch tiêm trùng [{conflict.VACCINES.VaccineName}] vào ngày {conflict.ScheduledDate:dd/MM/yyyy}.";
            }

            return View(schedule);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddVaccinationLog(int reminderScheduleId, int petId, int vaccineId, DateTime injectionDate, string batchNumber, string notes, DateTime? nextDueDate, bool? createNextReminder)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            int userId = GetVetID();
            if (userId <= 0)
            {
                TempData["ErrorMessage"] = "❌ Session hết hạn. Vui lòng đăng nhập lại.";
                return RedirectToAction("Login", "Account");
            }

            // Lấy hoặc tự động tạo hồ sơ Bác sĩ theo UserID
            var vetProfile = GetOrCreateVetProfile(userId);
            if (vetProfile == null)
            {
                TempData["ErrorMessage"] = "❌ Không tìm thấy hồ sơ bác sĩ. Vui lòng cập nhật hồ sơ cá nhân.";
                return RedirectToAction("Profile");
            }

            int vetId = vetProfile.VetID;
            Session["VetID"] = vetId;

            // 1. Kiểm tra tính hợp lệ của tham số
            var (isValid, errorMessage) = ValidateVaccinationLogInputs(reminderScheduleId, petId, vaccineId, injectionDate);
            if (!isValid)
            {
                TempData["ErrorMessage"] = errorMessage;
                return RedirectToAction("VaccinationLog", new { id = reminderScheduleId });
            }

            // 2. Kiểm tra Foreign Keys với VET_PROFILES.VetID
            var (exists, missingEntity) = VerifyForeignKeyRecords(petId, vaccineId, vetId);
            if (!exists)
            {
                TempData["ErrorMessage"] = $"❌ Dữ liệu không hợp lệ: {missingEntity}";
                return RedirectToAction("VaccinationLog", new { id = reminderScheduleId });
            }

            // 3. Thực hiện lưu vào Database bằng Transaction
            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    // Tránh vi phạm FK_Logs_Appointments: Chỉ gán AppointmentID nếu reminderScheduleId tồn tại trong bảng APPOINTMENTS
                    int? validAppointmentId = db.APPOINTMENTS.Any(a => a.AppointmentID == reminderScheduleId) ? (int?)reminderScheduleId : null;

                    var log = new VACCINATION_LOGS
                    {
                        PetID = petId,
                        VaccineID = vaccineId,
                        VetID = vetId,
                        InjectionDate = injectionDate,
                        BatchNumber = string.IsNullOrWhiteSpace(batchNumber) ? "LOT-DEFAULT" : batchNumber.Trim(),
                        ReactionNote = string.IsNullOrWhiteSpace(notes) ? "Không có phản ứng phụ" : notes.Trim(),
                        AppointmentID = validAppointmentId
                    };

                    db.VACCINATION_LOGS.Add(log);

                    // 1. Cập nhật trạng thái lịch hẹn hiện tại thành COMPLETED
                    var schedule = db.REMINDERS_SCHEDULE.Find(reminderScheduleId);
                    if (schedule != null)
                    {
                        schedule.Status = "COMPLETED";
                        db.Entry(schedule).State = EntityState.Modified;
                    }

                    // 2. Cập nhật các lịch hẹn trùng cùng đợt (hôm nay hoặc sắp tới <= 30 ngày) thành COMPLETED
                    var todayPlus30 = DateTime.Today.AddDays(30);
                    var duplicateSchedules = db.REMINDERS_SCHEDULE
                        .Where(r => r.PetID == petId && r.VaccineID == vaccineId && r.ReminderID != reminderScheduleId && r.ScheduledDate <= todayPlus30)
                        .ToList()
                        .Where(r => r.Status != null && (r.Status.Trim().ToUpper() == "PENDING" || r.Status.Trim().ToUpper() == "AWAITING_CONFIRM"))
                        .ToList();

                    foreach (var dup in duplicateSchedules)
                    {
                        dup.Status = "COMPLETED";
                        db.Entry(dup).State = EntityState.Modified;
                    }

                    // 3. Quản lý lịch tiêm nhắc lại theo tùy chọn Bác sĩ đã chỉ định
                    bool shouldCreateNext = createNextReminder ?? true;
                    if (shouldCreateNext)
                    {
                        var vaccine = db.VACCINES.Find(vaccineId);
                        int defaultDays = (vaccine != null && vaccine.RecommendedInterval > 0) ? vaccine.RecommendedInterval : 30;
                        DateTime targetNextDate = nextDueDate.HasValue && nextDueDate.Value > injectionDate ? nextDueDate.Value : injectionDate.AddDays(defaultDays);

                        var futureReminders = db.REMINDERS_SCHEDULE
                            .Where(r => r.PetID == petId && r.VaccineID == vaccineId && r.ScheduledDate > todayPlus30)
                            .ToList();

                        if (!futureReminders.Any())
                        {
                            var newFutureReminder = new REMINDERS_SCHEDULE
                            {
                                PetID = petId,
                                VaccineID = vaccineId,
                                ScheduledDate = targetNextDate,
                                Status = "PENDING",
                                IsRecurring = true
                            };
                            db.REMINDERS_SCHEDULE.Add(newFutureReminder);
                        }
                        else
                        {
                            var primaryFuture = futureReminders.First();
                            primaryFuture.ScheduledDate = targetNextDate;
                            primaryFuture.Status = "PENDING";
                            db.Entry(primaryFuture).State = EntityState.Modified;

                            if (futureReminders.Count > 1)
                            {
                                db.REMINDERS_SCHEDULE.RemoveRange(futureReminders.Skip(1));
                            }
                        }
                    }

                    db.SaveChanges();
                    transaction.Commit();

                    TempData["SuccessMessage"] = "Ghi nhận tiêm chủng thành công!";
                    return RedirectToAction("ScheduleList");
                }
                catch (System.Data.Entity.Validation.DbEntityValidationException dbEx)
                {
                    transaction.Rollback();
                    string detail = ExtractValidationErrors(dbEx);
                    System.Diagnostics.Debug.WriteLine($"❌ DbEntityValidationException: {detail}");
                    TempData["ErrorMessage"] = $"❌ Lỗi dữ liệu: {detail}";
                    return RedirectToAction("VaccinationLog", new { id = reminderScheduleId });
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    string detail = GetFullExceptionMessage(ex);
                    System.Diagnostics.Debug.WriteLine($"❌ Exception: {detail}");
                    TempData["ErrorMessage"] = $"❌ Lỗi hệ thống: {detail}";
                    return RedirectToAction("VaccinationLog", new { id = reminderScheduleId });
                }
            }
        }

        // GET: /Vet/PrintVaccinationBook/{id}
        public ActionResult PrintVaccinationBook(int id)
        {
            var pet = db.PETS
                .Include(p => p.USERS)
                .Include(p => p.VACCINATION_LOGS.Select(l => l.VACCINES))
                .Include(p => p.VACCINATION_LOGS.Select(l => l.VET_PROFILES))
                .Include(p => p.REMINDERS_SCHEDULE.Select(r => r.VACCINES))
                .FirstOrDefault(p => p.PetID == id);

            if (pet == null) return HttpNotFound();

            return View(pet);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}

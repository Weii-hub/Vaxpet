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

        private int GetVetID() => Convert.ToInt32(Session["UserID"]);

        // ══════════════════════════════════════════════
        // 1. DUYỆT LỊCH HẸN DO DÂN TỰ ĐẶT (AWAITING_CONFIRM)
        // GET: /Vet/ApproveSchedules
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult ApproveSchedules()
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            // Nạp dữ liệu liên kết bằng chuỗi tường minh để tránh lỗi liên kết Context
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

            // Sửa đổi từ .Find(scheduleId) thành .Find(reminderId) khớp với khóa chính database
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

        // ══════════════════════════════════════════════
        // 2. XEM TOÀN BỘ LỊCH HẸN ĐÃ DUYỆT SẮP TỚI
        // GET: /Vet/ScheduleList
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult ScheduleList(string searchPetName, DateTime? startDate, DateTime? endDate)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            var schedulesQuery = db.REMINDERS_SCHEDULE
                                   .Include("PETS")
                                   .Include("VACCINES")
                                   .Where(r => r.Status.Trim().ToUpper() == "PENDING" || r.Status.Trim().ToUpper() == "COMPLETED")
                                   .AsQueryable();

            if (startDate.HasValue) schedulesQuery = schedulesQuery.Where(r => r.ScheduledDate >= startDate.Value);
            if (endDate.HasValue) schedulesQuery = schedulesQuery.Where(r => r.ScheduledDate <= endDate.Value);

            if (!string.IsNullOrWhiteSpace(searchPetName))
            {
                string cleanName = searchPetName.Trim();
                schedulesQuery = schedulesQuery.Where(r => r.PETS.PetName.Contains(cleanName));
            }

            var schedules = schedulesQuery.OrderBy(r => r.ScheduledDate).ToList();

            ViewBag.SearchPetName = searchPetName;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");

            return View(schedules);
        }

        // ══════════════════════════════════════════════
        // 3. TRA CỨU HỒ SƠ THÚ CƯNG TẠI QUẦY KHÁM
        // GET: /Vet/SearchPet
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult SearchPet(string query)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            var petResults = new List<PETS>();
            if (!string.IsNullOrWhiteSpace(query))
            {
                string cleanQuery = query.Trim();
                petResults = db.PETS.Where(p => p.PetName.Contains(cleanQuery) || p.MicrochipID == cleanQuery).ToList();
            }

            ViewBag.CurrentQuery = query;
            return View(petResults);
        }

        // GET: /Vet/PetMedicalHistory/{id}
        [HttpGet]
        public ActionResult PetMedicalHistory(int id)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            // Nạp dữ liệu lịch sử tiêm phòng và lịch nhắc nhở theo đúng cấu trúc thực thể của bạn
            var pet = db.PETS
                        .Include("VACCINATION_LOGS.VACCINES")
                        .Include("REMINDERS_SCHEDULE.VACCINES")
                        .FirstOrDefault(p => p.PetID == id);

            if (pet == null) return HttpNotFound();

            ViewBag.VaccinesList = db.VACCINES.ToList();

            return View(pet);
        }

        // ══════════════════════════════════════════════
        // 4. TIẾN HÀNH TIÊM VÀ CẬP NHẬT TRẠNG THÁI (COMPLETED)
        // POST: /Vet/AddVaccinationLog
        // ══════════════════════════════════════════════
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddVaccinationLog(int petId, int vaccineId, DateTime injectionDate, string batchNumber, string notes, int? reminderScheduleId)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account");

            try
            {
                string safeBatchNumber = string.IsNullOrWhiteSpace(batchNumber) ? "LOT-DEFAULT" : batchNumber.Trim();
                string safeReactionNote = string.IsNullOrWhiteSpace(notes) ? "Không có phản ứng phụ" : notes.Trim();

                // Lưu dữ liệu vào bảng nhật ký thực tế của bạn
                var log = new VACCINATION_LOGS
                {
                    PetID = petId,
                    VaccineID = vaccineId,
                    InjectionDate = injectionDate,
                    BatchNumber = safeBatchNumber,
                    ReactionNote = safeReactionNote,
                    VetID = GetVetID()
                };
                db.VACCINATION_LOGS.Add(log);

                // Nếu mũi tiêm này đi kèm từ một lịch nhắc đặt trước, cập nhật trạng thái của lịch đó
                if (reminderScheduleId.HasValue && reminderScheduleId.Value > 0)
                {
                    var schedule = db.REMINDERS_SCHEDULE.Find(reminderScheduleId.Value);
                    if (schedule != null)
                    {
                        schedule.Status = "COMPLETED";
                        db.Entry(schedule).State = EntityState.Modified;
                    }
                }

                db.SaveChanges();
                TempData["SuccessMessage"] = "Đã lưu thông tin tiêm chủng thành công vào hồ sơ y tế!";
            }
            catch (System.Data.Entity.Validation.DbEntityValidationException dbEx)
            {
                string fullErrorMessage = "Lỗi dữ liệu: ";
                foreach (var validationErrors in dbEx.EntityValidationErrors)
                {
                    foreach (var validationError in validationErrors.ValidationErrors)
                        fullErrorMessage += string.Format("Trường [{0}]: {1}; ", validationError.PropertyName, validationError.ErrorMessage);
                }
                TempData["ErrorMessage"] = fullErrorMessage;
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Lỗi hệ thống: " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message);
            }

            return RedirectToAction("PetMedicalHistory", new { id = petId });
        }
        [HttpGet]
        public ActionResult Profile()
        {
            if (!IsVetLoggedIn())
            {
                return RedirectToAction("Login", "Account", new { area = "" });
            }

            // Lấy UserID từ Session
            int userId = Convert.ToInt32(Session["UserID"]);

            // Tìm trực tiếp trong bảng USERS và kèm theo hồ sơ VET_PROFILES
            var user = db.USERS.Include("VET_PROFILES").FirstOrDefault(u => u.UserID == userId);

            if (user == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy tài khoản người dùng.";
                return RedirectToAction("ScheduleList");
            }

            ViewBag.Title = "Thông tin tài khoản Bác sĩ";
            return View(user); // Truyền model USERS sang View
        }

        // POST: /Vet/Profile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Profile(USERS model)
        {
            if (!IsVetLoggedIn()) return RedirectToAction("Login", "Account", new { area = "" });

            if (ModelState.IsValid)
            {
                try
                {
                    // Tìm user hiện tại trong DB bao gồm cả Profile
                    var currentUser = db.USERS.Include("VET_PROFILES").FirstOrDefault(u => u.UserID == model.UserID);
                    if (currentUser != null)
                    {
                        // 1. Cập nhật thông tin cốt lõi ở bảng USERS
                        currentUser.FullName = model.FullName;
                        currentUser.PhoneNumber = model.PhoneNumber;

                        // Cập nhật lại Session hiển thị ngay lập tức
                        Session["FullName"] = model.FullName;

                        // 2. Cập nhật thông tin chi tiết ở bảng hồ sơ hành nghề liên kết
                        var vetProfile = currentUser.VET_PROFILES.FirstOrDefault();
                        if (vetProfile != null)
                        {
                            // Đọc các giá trị text từ Form gửi lên qua Request.Form
                            vetProfile.LicenseNumber = Request.Form["LicenseNumber"];
                            vetProfile.ClinicName = Request.Form["ClinicName"];
                            vetProfile.ClinicAddress = Request.Form["ClinicAddress"];
                        }

                        db.SaveChanges();
                        TempData["SuccessMessage"] = "Cập nhật thông tin hồ sơ thành công!";
                        return RedirectToAction("Profile");
                    }
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = "Lỗi khi lưu dữ liệu: " + ex.Message;
                }
            }
            return View(model);
        }
        public ActionResult SearchAndDetails(string query, int? petId)
        {
            // Tìm chi tiết thú cưng
            if (petId.HasValue)
            {
                var pet = db.PETS.Include("CUSTOMERS").FirstOrDefault(p => p.PetID == petId.Value);
                if (pet != null)
                {
                    ViewBag.SelectedPet = pet;
                    ViewBag.InjectionHistory = db.VACCINATION_LOGS
                                                 .Where(l => l.PetID == petId.Value)
                                                 .OrderByDescending(l => l.InjectionDate)
                                                 .ToList();
                }
                return View();
            }

            // Lọc danh sách thú cưng
            var petList = db.PETS.Include("CUSTOMERS").AsQueryable();
            if (!string.IsNullOrEmpty(query))
            {
                ViewBag.CurrentQuery = query;
                petList = petList.Where(p => p.PetName.Contains(query) || p.USERS.FullName.Contains(query));
            }

            return View(petList.ToList());
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
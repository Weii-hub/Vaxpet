using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using WebTiemPet.Models;

namespace WebTiemPet.Controllers
{
    public class CustomerController : Controller
    {
        private readonly PetVaccinationDBEntities db = new PetVaccinationDBEntities();

        private bool IsLoggedIn() => Session["UserID"] != null;
        private int GetUserID() => Convert.ToInt32(Session["UserID"]);

        // GET: /Customer/Dashboard
        [HttpGet]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public ActionResult Dashboard()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userID = GetUserID();
            var today = DateTime.Today;
            var next30 = today.AddDays(30);

            // Đồng bộ thông tin Avatar & Họ tên lên Sidebar
            var userProfile = db.USER_PROFILES.FirstOrDefault(p => p.UserID == userID);
            Session["AvatarUrl"] = userProfile?.AvatarUrl ?? "";
            Session["FullName"] = userProfile?.FullName ?? "Khách hàng";

            var pets = db.PETS.Where(p => p.OwnerID == userID).ToList();
            var petIDs = pets.Select(p => p.PetID).ToList();

            var pendingCount = db.REMINDERS_SCHEDULE
                                 .Count(r => petIDs.Contains(r.PetID)
                                          && r.Status.Trim().ToUpper() == "PENDING"
                                          && r.ScheduledDate >= today
                                          && r.ScheduledDate <= next30);

            var overdueCount = db.REMINDERS_SCHEDULE
                                 .Count(r => petIDs.Contains(r.PetID)
                                          && r.Status.Trim().ToUpper() == "PENDING"
                                          && r.ScheduledDate < today);

            ViewBag.TotalPets = pets.Count;
            ViewBag.PendingCount = pendingCount;
            ViewBag.OverdueCount = overdueCount;

            return View(pets); // Model truyền thẳng danh sách List<PETS> chuẩn
        }

        // GET: /Customer/PetList
        public ActionResult PetList()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userID = GetUserID();
            var pets = db.PETS.Where(p => p.OwnerID == userID).ToList();
            return View(pets);
        }

        // GET: /Customer/PetCreate
        public ActionResult PetCreate()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            return View();
        }

        // POST: /Customer/PetCreate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PetCreate(PETS pet)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(pet.MicrochipID))
            {
                pet.MicrochipID = "TEMP-" + Guid.NewGuid().ToString().Substring(0, 8).ToUpper();
            }
            else
            {
                bool isChipExist = db.PETS.Any(p => p.MicrochipID == pet.MicrochipID);
                if (isChipExist)
                {
                    ModelState.AddModelError("MicrochipID", "Mã số Microchip này đã được đăng ký!");
                }
            }

            if (ModelState.IsValid)
            {
                pet.OwnerID = GetUserID();
                db.PETS.Add(pet);
                db.SaveChanges();
                return RedirectToAction("PetList");
            }
            return View(pet);
        }

        // GET: /Customer/PetDetail/{id}
        public ActionResult PetDetail(int? id)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            if (id == null)
                return RedirectToAction("Dashboard");

            var pet = db.PETS
                .Include(p => p.VACCINATION_LOGS.Select(l => l.VACCINES))
                .Include(p => p.VACCINATION_LOGS.Select(l => l.VET_PROFILES))
                .Include(p => p.REMINDERS_SCHEDULE.Select(r => r.VACCINES))
                .FirstOrDefault(p => p.PetID == id);

            if (pet == null)
                return HttpNotFound();

            if (pet.OwnerID != GetUserID())
                return new HttpStatusCodeResult(System.Net.HttpStatusCode.Forbidden);

            return View(pet);
        }

        // POST: /Customer/PetDelete/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PetDelete(int id)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            var pet = db.PETS.Find(id);
            if (pet != null && pet.OwnerID == GetUserID())
            {
                // Xóa các dữ liệu phụ thuộc trước để tránh lỗi ràng buộc FK
                var reminders = db.REMINDERS_SCHEDULE.Where(r => r.PetID == id);
                db.REMINDERS_SCHEDULE.RemoveRange(reminders);

                var logs = db.VACCINATION_LOGS.Where(l => l.PetID == id);
                db.VACCINATION_LOGS.RemoveRange(logs);

                db.PETS.Remove(pet);
                db.SaveChanges();
            }
            return RedirectToAction("PetList");
        }
        // Thêm các Action này vào trong class CustomerController của bạn

        // GET: /Customer/Profile
        [HttpGet]
        public ActionResult Profile()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userID = GetUserID();

            // Eager loading bảng USER_PROFILES liên kết qua Navigation Property
            var user = db.USERS.Include(u => u.USER_PROFILES).FirstOrDefault(u => u.UserID == userID);
            if (user == null)
                return HttpNotFound();

            return View(user);
        }

        // POST: /Customer/UpdateProfile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateProfile(USER_PROFILES profileInput)
        {
            int userId = (int)Session["UserID"];
            var dbUser = db.USERS.Find(userId);
            var dbProfile = db.USER_PROFILES.FirstOrDefault(p => p.UserID == userId);

            // 1. Cập nhật thông tin cơ bản vào bảng USERS
            dbUser.FullName = profileInput.FullName;
            dbUser.PhoneNumber = profileInput.PhoneNumber;

            // 2. Cập nhật hoặc tạo mới thông tin chi tiết trong USER_PROFILES
            if (dbProfile == null)
            {
                dbProfile = new USER_PROFILES { UserID = userId };
                db.USER_PROFILES.Add(dbProfile);
            }
            dbProfile.FullName = profileInput.FullName;
            dbProfile.PhoneNumber = profileInput.PhoneNumber;
            dbProfile.Address = profileInput.Address;
            dbProfile.Bio = profileInput.Bio;
            dbProfile.DateOfBirth = profileInput.DateOfBirth;
            dbProfile.Gender = profileInput.Gender;
            dbProfile.AvatarUrl = profileInput.AvatarUrl;

            db.SaveChanges();
            return RedirectToAction("Profile");
        }

        // POST: /Customer/ChangePassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(string CurrentPassword, string NewPassword, string ConfirmPassword)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userID = GetUserID();
            var user = db.USERS.Find(userID);

            if (user == null)
                return HttpNotFound();

            // Kiểm tra mật khẩu cũ (Giả định so khớp chuỗi trực tiếp hoặc qua hàm Hash tùy cấu trúc hệ thống của bạn)
            if (user.PasswordHash != CurrentPassword)
            {
                TempData["PasswordError"] = "Mật khẩu hiện tại không chính xác.";
                return RedirectToAction("Profile");
            }

            if (NewPassword != ConfirmPassword)
            {
                TempData["PasswordError"] = "Xác nhận mật khẩu mới không khớp.";
                return RedirectToAction("Profile");
            }

            // Cập nhật mật khẩu mới
            user.PasswordHash = NewPassword;
            db.Entry(user).State = EntityState.Modified;
            db.SaveChanges();

            TempData["PasswordSuccess"] = "Thay đổi mật khẩu bảo mật thành công.";
            return RedirectToAction("Profile");
        }

        // GET: /Customer/SearchVaccine
        [HttpGet]
        public ActionResult SearchVaccine(string query)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            var vaccinesQuery = db.VACCINES.AsQueryable();

            if (!string.IsNullOrWhiteSpace(query))
            {
                string cleanQuery = query.Trim().ToLower();
                vaccinesQuery = vaccinesQuery.Where(v =>
                    v.VaccineName.ToLower().Contains(cleanQuery) ||
                    v.DiseaseTarget.ToLower().Contains(cleanQuery) ||
                    v.Manufacturer.ToLower().Contains(cleanQuery));
            }

            var result = vaccinesQuery.OrderBy(v => v.VaccineName).ToList();

            ViewBag.CurrentQuery = query;
            ViewBag.TotalCount = result.Count;

            return View(result);
        }

        // GET: /Customer/CreateAppointment
        [HttpGet]
        public ActionResult CreateAppointment(int? petId, int? vaccineId)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int ownerId = GetUserID();
            var pets = db.PETS.Where(p => p.OwnerID == ownerId).ToList();

            if (!pets.Any())
            {
                TempData["ErrorMessage"] = "Bạn cần đăng ký ít nhất 1 bé thú cưng trước khi đặt lịch tiêm.";
                return RedirectToAction("PetCreate");
            }

            ViewBag.Pets = pets;
            ViewBag.Vaccines = db.VACCINES.Where(v => v.Status == null || v.Status.Trim().ToLower() == "active").OrderBy(v => v.VaccineName).ToList();

            ViewBag.SelectedPetId = petId;
            ViewBag.SelectedVaccineId = vaccineId;

            return View();
        }

        // POST: /Customer/CreateAppointment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CreateAppointment(int petId, int vaccineId, DateTime scheduledDate, string notes)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int ownerId = GetUserID();
            var pet = db.PETS.FirstOrDefault(p => p.PetID == petId && p.OwnerID == ownerId);
            if (pet == null)
            {
                TempData["ErrorMessage"] = "Thú cưng không hợp lệ hoặc không thuộc sở hữu của bạn.";
                return RedirectToAction("CreateAppointment");
            }

            if (scheduledDate < DateTime.Today)
            {
                TempData["ErrorMessage"] = "Ngày hẹn tiêm không thể trong quá khứ.";
                return RedirectToAction("CreateAppointment", new { petId, vaccineId });
            }

            var schedule = new REMINDERS_SCHEDULE
            {
                PetID = petId,
                VaccineID = vaccineId,
                ScheduledDate = scheduledDate,
                Status = "AWAITING_CONFIRM",
                IsRecurring = false
            };

            db.REMINDERS_SCHEDULE.Add(schedule);
            db.SaveChanges();

            TempData["SuccessMessage"] = "Đã gửi yêu cầu đặt lịch tiêm chủng thành công! Vui lòng chờ Bác sĩ duyệt lịch.";
            return RedirectToAction("PetDetail", new { id = petId });
        }

        // POST: /Customer/AddHealthNote (BM38: Nhật ký sức khỏe thú cưng)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddHealthNote(int petId, string noteText)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(noteText))
            {
                TempData["ErrorMessage"] = "Nội dung ghi chú sức khỏe không được để trống.";
                return RedirectToAction("PetDetail", new { id = petId });
            }

            int ownerId = GetUserID();
            var pet = db.PETS.FirstOrDefault(p => p.PetID == petId && p.OwnerID == ownerId);
            if (pet == null) return HttpNotFound();

            string formattedNote = $"[{DateTime.Now:dd/MM/yyyy HH:mm}] {noteText.Trim()}";
            if (string.IsNullOrEmpty(pet.Breed))
            {
                pet.Breed = formattedNote;
            }
            else
            {
                pet.Breed = formattedNote + " | " + pet.Breed;
            }

            db.Entry(pet).State = EntityState.Modified;
            db.SaveChanges();

            TempData["SuccessMessage"] = "Đã ghi nhận nhật ký theo dõi sức khỏe cho thú cưng!";
            return RedirectToAction("PetDetail", new { id = petId });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
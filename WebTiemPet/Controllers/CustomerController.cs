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

        // Hàm kiểm tra đăng nhập dùng chung cho toàn bộ Controller
        private bool IsLoggedIn() => Session["UserID"] != null;
        private int GetUserID() => Convert.ToInt32(Session["UserID"]);

        // ══════════════════════════════════════════════
        // 1. GET: /Customer/Dashboard
        // ══════════════════════════════════════════════
        [HttpGet]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public ActionResult Dashboard()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userID = GetUserID();
            var today = DateTime.Today;
            var next30 = today.AddDays(30);

            // ── ĐỒNG BỘ AVATAR LÊN SIDEBAR ──────────────────────────────────
            // Truy vấn thông tin profile để lấy AvatarUrl nạp vào Session
            var userProfile = db.USER_PROFILES.FirstOrDefault(p => p.UserID == userID);
            Session["AvatarUrl"] = userProfile?.AvatarUrl ?? "";
            // Nếu có tên đầy đủ trong hồ sơ thì đồng bộ luôn hiển thị tên
            if (userProfile != null && !string.IsNullOrEmpty(userProfile.FullName))
            {
                Session["FullName"] = userProfile.FullName;
            }
            // ────────────────────────────────────────────────────────────────

            // Lấy danh sách thú cưng của người dùng
            var pets = db.PETS.Where(p => p.OwnerID == userID).ToList();
            var petIDs = pets.Select(p => p.PetID).ToList();

            // Đếm chính xác toàn bộ lịch PENDING thực tế hiển thị trên danh sách sắp tới
            var pendingCount = db.REMINDERS_SCHEDULE
                                 .Count(r => petIDs.Contains(r.PetID)
                                          && r.Status.Trim().ToUpper() == "PENDING"
                                          && r.ScheduledDate >= today
                                          && r.ScheduledDate <= next30);

            var overdueCount = db.REMINDERS_SCHEDULE
                                 .Count(r => petIDs.Contains(r.PetID)
                                          && r.Status.Trim().ToUpper() == "PENDING"
                                          && r.ScheduledDate < today);

            var upcomingReminders = db.REMINDERS_SCHEDULE
                                      .Include("PETS")
                                      .Include("VACCINES")
                                      .Where(r => petIDs.Contains(r.PetID)
                                               && r.Status.Trim().ToUpper() == "PENDING"
                                               && r.ScheduledDate >= today
                                               && r.ScheduledDate <= next30)
                                      .OrderBy(r => r.ScheduledDate)
                                      .ToList();

            var overdueReminders = db.REMINDERS_SCHEDULE
                                     .Include("PETS")
                                     .Include("VACCINES")
                                     .Where(r => petIDs.Contains(r.PetID)
                                              && r.Status.Trim().ToUpper() == "PENDING"
                                              && r.ScheduledDate < today)
                                     .OrderByDescending(r => r.ScheduledDate)
                                     .Take(5)
                                     .ToList();

            // Đổ chuẩn dữ liệu ra giao diện hiển thị
            ViewBag.TotalPets = pets.Count;
            ViewBag.PendingCount = pendingCount;
            ViewBag.OverdueCount = overdueCount;
            ViewBag.Pets = pets;
            ViewBag.UpcomingReminders = upcomingReminders;
            ViewBag.OverdueReminders = overdueReminders;
            ViewBag.Today = today;

            return View(pets);
        }

        // ══════════════════════════════════════════════
        // 2. GET: /Customer/PetList
        // ══════════════════════════════════════════════
        public ActionResult PetList()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userID = GetUserID();
            var pets = db.PETS.Where(p => p.OwnerID == userID).ToList();
            return View(pets);
        }

        // ══════════════════════════════════════════════
        // 3. GET: /Customer/PetCreate
        // ══════════════════════════════════════════════
        public ActionResult PetCreate()
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            return View();
        }

        // ══════════════════════════════════════════════
        // POST: /Customer/PetCreate
        // ══════════════════════════════════════════════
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
                    ModelState.AddModelError("MicrochipID", "Mã số Microchip này đã được đăng ký cho một thú cưng khác!");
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

        // ══════════════════════════════════════════════
        // 4. GET: /Customer/PetDetail/{id}
        // ══════════════════════════════════════════════
        public ActionResult PetDetail(int? id)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            if (id == null)
            {
                return RedirectToAction("Dashboard", "Customer");
            }

            var pet = db.PETS
                .Include(p => p.VACCINATION_LOGS)
                .Include(p => p.REMINDERS_SCHEDULE)
                .FirstOrDefault(p => p.PetID == id);

            if (pet == null)
            {
                return HttpNotFound();
            }

            if (pet.OwnerID != GetUserID())
            {
                return new HttpStatusCodeResult(System.Net.HttpStatusCode.Forbidden);
            }

            return View(pet);
        }
        [HttpGet]
        public ActionResult Profile()
        {
            // Giả sử bạn lưu UserID của người đăng nhập trong Session khi Login thành công
            if (Session["UserID"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            int userId = Convert.ToInt32(Session["UserID"]);
            var user = db.USERS.Include("USER_PROFILES").FirstOrDefault(u => u.UserID == userId);

            return View(user);
        }

        // 2. XỬ LÝ CẬP NHẬT HỒ SƠ CHI TIẾT
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateProfile(string FullName, string PhoneNumber, DateTime? DateOfBirth, string Gender, string Address, string Bio, string AvatarUrl)
        {
            if (!IsLoggedIn())
                return RedirectToAction("Login", "Account");

            int userId = GetUserID();

            try
            {
                // Tìm bản ghi hồ sơ con trong bảng USER_PROFILES
                var profile = db.USER_PROFILES.FirstOrDefault(p => p.UserID == userId);

                if (profile == null)
                {
                    // Nếu chưa từng có bản ghi hồ sơ, tiến hành tạo mới hoàn toàn (1-1)
                    profile = new USER_PROFILES
                    {
                        UserID = userId,
                        FullName = FullName,
                        PhoneNumber = PhoneNumber,
                        DateOfBirth = DateOfBirth,
                        Gender = Gender,
                        Address = Address,
                        Bio = Bio,
                        AvatarUrl = AvatarUrl,
                        UpdatedAt = DateTime.Now
                    };
                    db.USER_PROFILES.Add(profile);
                }
                else
                {
                    // Nếu đã có bản ghi, thực hiện cập nhật đè dữ liệu mới lên
                    profile.FullName = FullName;
                    profile.PhoneNumber = PhoneNumber;
                    profile.DateOfBirth = DateOfBirth;
                    profile.Gender = Gender;
                    profile.Address = Address;
                    profile.Bio = Bio;
                    profile.AvatarUrl = AvatarUrl;
                    profile.UpdatedAt = DateTime.Now;
                }

                db.SaveChanges();

                // Cập nhật lại Session ngay lập tức để Sidebar đổi giao diện theo thời gian thực
                Session["FullName"] = FullName;
                Session["AvatarUrl"] = AvatarUrl; // Ép session nhận link ảnh mới vừa lưu

                TempData["SuccessMessage"] = "Cập nhật hồ sơ cá nhân thành công!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi lưu: " + ex.Message;
            }

            return RedirectToAction("Profile");
        }
        // 3. XỬ LÝ THAY ĐỔI MẬT KHẨU
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(string CurrentPassword, string NewPassword, string ConfirmPassword)
        {
            if (Session["UserID"] == null) return RedirectToAction("Login", "Account");
            int userId = Convert.ToInt32(Session["UserID"]);

            var user = db.USERS.FirstOrDefault(u => u.UserID == userId);
            if (user == null)
            {
                TempData["ErrorMessage"] = "Tài khoản không tồn tại.";
                return RedirectToAction("Profile");
            }

            // Kiểm tra mật khẩu cũ (Nếu bạn có mã hóa MD5/BCrypt thì bổ sung hàm mã hóa vào đây để so sánh)
            if (user.PasswordHash != CurrentPassword)
            {
                TempData["ErrorMessage"] = "Mật khẩu hiện tại không chính xác!";
                return RedirectToAction("Profile");
            }

            if (NewPassword != ConfirmPassword)
            {
                TempData["ErrorMessage"] = "Xác nhận mật khẩu mới không trùng khớp!";
                return RedirectToAction("Profile");
            }

            try
            {
                user.PasswordHash = NewPassword; // Gán mật khẩu mới
                db.SaveChanges();
                TempData["SuccessMessage"] = "Đổi mật khẩu bảo mật thành công!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Lỗi đổi mật khẩu: " + ex.Message;
            }

            return RedirectToAction("Profile");
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PetDelete(int id)
        {
            var pet = db.PETS.Find(id);
            if (pet != null)
            {
                db.PETS.Remove(pet);
                db.SaveChanges();
            }
            return RedirectToAction("PetList"); // Hoặc tên Action trả về danh sách thú cưng của bạn
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PetUpdate(WebTiemPet.Models.PETS updatedPet)
        {
            if (ModelState.IsValid)
            {
                var pet = db.PETS.Find(updatedPet.PetID);
                if (pet != null)
                {
                    // Cập nhật các thông tin được phép sửa đổi
                    pet.PetName = updatedPet.PetName;
                    pet.Species = updatedPet.Species;
                    pet.Gender = updatedPet.Gender;
                    pet.Breed = updatedPet.Breed;
                    pet.DateOfBirth = updatedPet.DateOfBirth;
                    pet.MicrochipID = updatedPet.MicrochipID;

                    db.SaveChanges();
                    return RedirectToAction("PetDetail", new { id = pet.PetID });
                }
            }

            // Nếu dữ liệu không hợp lệ, tải lại trang chi tiết kèm lỗi
            return RedirectToAction("PetDetail", new { id = updatedPet.PetID });
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
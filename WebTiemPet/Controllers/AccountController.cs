using Microsoft.AspNet.Identity;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Mvc;
using WebTiemPet.Models;

namespace WebTiemPet.Controllers
{
    public class AccountController : Controller
    {
        private readonly PetVaccinationDBEntities db = new PetVaccinationDBEntities();

        // ══════════════════════════════════════════════
        // 1. GET: /Account/Login
        // ══════════════════════════════════════════════
        [HttpGet]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public ActionResult Login(string returnUrl)
        {
            // Nếu đã đăng nhập thành công trước đó, tự động điều hướng theo quyền
            if (Session["UserID"] != null && Session["RoleID"] != null)
            {
                return RedirectByRole(Convert.ToInt32(Session["RoleID"]));
            }

            ViewBag.ReturnUrl = returnUrl;

            // NẾU CHƯA ĐĂNG NHẬP: Trả về giao diện trang đăng nhập gốc, TUYỆT ĐỐI không gọi RedirectByRole ở đây!
            return View("~/Views/Home/Login.cshtml", new LoginViewModel());
        }

        // ══════════════════════════════════════════════
        // 2. POST: /Account/Login
        // ══════════════════════════════════════════════
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(LoginViewModel model, string returnUrl)
        {
            if (!ModelState.IsValid)
                return View("~/Views/Home/Login.cshtml", model);

            string hashed = HashPassword(model.Password);

            var user = db.USERS.FirstOrDefault(u => u.Email.Trim().ToLower() == model.Email.Trim().ToLower() && u.PasswordHash == hashed);

            if (user == null)
            {
                ModelState.AddModelError("", "Email hoặc mật khẩu không chính xác.");
                return View("~/Views/Home/Login.cshtml", model);
            }

            if (user.Status != null && user.Status.Trim().ToLower() == "inactive")
            {
                ModelState.AddModelError("", "Tài khoản đã bị vô hiệu hoá. Liên hệ quản trị viên.");
                return View("~/Views/Home/Login.cshtml", model);
            }

            string roleName = user.ROLES != null ? user.ROLES.RoleName.Trim() : "Customer";

            // Thiết lập phiên lưu trữ
            Session["UserID"] = user.UserID;
            Session["FullName"] = user.FullName;
            Session["Email"] = user.Email;
            Session["RoleID"] = user.RoleID;
            Session["RoleName"] = roleName;
            Session["PhoneNumber"] = user.PhoneNumber;

            if (user.RoleID == 2)
            {
                var vetProfile = db.VET_PROFILES.FirstOrDefault(vp => vp.UserID == user.UserID);
                if (vetProfile == null)
                {
                    vetProfile = new VET_PROFILES
                    {
                        UserID = user.UserID,
                        FullName = user.FullName ?? "Bác sĩ thú y",
                        PhoneNumber = user.PhoneNumber ?? "",
                        ClinicName = "Phòng khám thú y",
                        LicenseNumber = "BS-" + user.UserID + "-" + Guid.NewGuid().ToString().Substring(0, 4).ToUpper(),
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
                Session["VetID"] = vetProfile.VetID;
                if (!string.IsNullOrEmpty(vetProfile.AvatarUrl))
                {
                    Session["AvatarUrl"] = vetProfile.AvatarUrl;
                }
                if (!string.IsNullOrEmpty(vetProfile.FullName))
                {
                    Session["FullName"] = vetProfile.FullName;
                }
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            // ĐIỀU HƯỚNG CHÍNH XÁC: Truyền trực tiếp ID từ tài khoản vừa đăng nhập thành công
            return RedirectByRole(user.RoleID);
        }

        // ══════════════════════════════════════════════
        // 3. GET: /Account/Register
        // ══════════════════════════════════════════════
        [HttpGet]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public ActionResult Register()
        {
            if (Session["UserID"] != null && Session["RoleID"] != null)
                return RedirectByRole(Convert.ToInt32(Session["RoleID"]));

            return View("~/Views/Home/Register.cshtml", new RegisterViewModel());
        }

        // ══════════════════════════════════════════════
        // 4. POST: /Account/Register
        // ══════════════════════════════════════════════
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View("~/Views/Home/Register.cshtml", model);

            if (db.USERS.Any(u => u.Email == model.Email.Trim().ToLower()))
            {
                ModelState.AddModelError("Email", "Email này đã được sử dụng.");
                return View("~/Views/Home/Register.cshtml", model);
            }

            if (model.Password != model.ConfirmPassword)
            {
                ModelState.AddModelError("ConfirmPassword", "Mật khẩu xác nhận không khớp.");
                return View("~/Views/Home/Register.cshtml", model);
            }

            var petOwnerRole = db.ROLES.FirstOrDefault(r => r.RoleName == "Pet_Owner" || r.RoleName == "Customer");
            int defaultRoleId = petOwnerRole != null ? petOwnerRole.RoleID : 3;

            var newUser = new USERS
            {
                FullName = model.FullName.Trim(),
                Email = model.Email.Trim().ToLower(),
                PhoneNumber = model.PhoneNumber?.Trim(),
                PasswordHash = HashPassword(model.Password),
                RoleID = defaultRoleId,
                CreatedAt = DateTime.Now,
                Status = "ACTIVE"
            };

            db.USERS.Add(newUser);
            db.SaveChanges();

            TempData["RegisterSuccess"] = "Đăng ký thành công! Hãy đăng nhập để tiếp tục.";
            return RedirectToAction("Login", "Account");
        }

        // ══════════════════════════════════════════════
        // 5. POST: /Account/Logout
        // ══════════════════════════════════════════════
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Logout()
        {
            Session.Clear();
            Session.Abandon();

            Response.Cookies.Add(new System.Web.HttpCookie("ASP.NET_SessionId", ""));

            Response.Cache.SetCacheability(System.Web.HttpCacheability.NoCache);
            Response.Cache.SetExpires(DateTime.UtcNow.AddHours(-1));
            Response.Cache.SetNoStore();

            return RedirectToAction("Login", "Account");
        }

        // Hàm bổ trợ kiểm tra RoleID dạng số nguyên (Cố định, bảo mật cao)
        private ActionResult RedirectByRole(int roleId)
        {
            if (roleId == 1) // Admin
                return RedirectToAction("OverviewReport", "Admin");

            if (roleId == 2) // Bác sĩ thú y (Vet - Tài khoản MON2 sau khi bạn sửa DB)
                return RedirectToAction("ScheduleList", "Vet");

            // Khách hàng / Mặc định (RoleID = 3)
            return RedirectToAction("Dashboard", "Customer");
        }

        public static string HashPassword(string password)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(bytes);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
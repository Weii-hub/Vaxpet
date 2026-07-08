using System;
using System.Linq;
using System.Web.Mvc;
using WebTiemPet.Models;

namespace WebTiemPet.Controllers
{
    public class ScheduleController : Controller
    {
        private PetVaccinationDBEntities db = new PetVaccinationDBEntities();

        // Kiểm tra nhanh tình trạng đăng nhập của phiên làm việc
        private bool IsLoggedIn() => Session["UserID"] != null;

        // ══════════════════════════════════════════════
        // 1. GET: /Schedule/Create/{id}
        // ══════════════════════════════════════════════
        [HttpGet]
        public ActionResult Create(int id)
        {
            // Nếu mất Session hoặc chưa đăng nhập, đá về trang đăng nhập
            if (!IsLoggedIn())
            {
                return RedirectToAction("Login", "Account");
            }

            PETS pet = db.PETS.Find(id);
            if (pet == null)
            {
                return HttpNotFound();
            }

            // Bảo mật: Không cho phép đặt lịch cho thú cưng của người khác qua URL
            int currentUserId = Convert.ToInt32(Session["UserID"]);
            if (pet.OwnerID != currentUserId)
            {
                return new HttpStatusCodeResult(System.Net.HttpStatusCode.Forbidden);
            }

            // Đổ danh sách vắc xin hoạt động vào DropdownList
            ViewBag.Vaccines = db.VACCINES.Where(v => v.Status == "Active").ToList();

            return View(pet);
        }

        // ══════════════════════════════════════════════
        // 2. POST: /Schedule/CreateSchedule
        // ══════════════════════════════════════════════
        [HttpPost]
        public ActionResult CreateSchedule(int PetID, int VaccineID, DateTime ScheduledDate)
        {
            if (!IsLoggedIn())
            {
                return RedirectToAction("Login", "Account");
            }

            try
            {
                REMINDERS_SCHEDULE schedule = new REMINDERS_SCHEDULE
                {
                    PetID = PetID,
                    VaccineID = VaccineID,
                    ScheduledDate = ScheduledDate,
                    Status = "PENDING", // Đồng bộ in hoa để hiển thị chuẩn trên Dashboard và PetDetail
                    LastNotifiedAt = null
                };

                db.REMINDERS_SCHEDULE.Add(schedule);
                db.SaveChanges();
            }
            catch (Exception)
            {
                // Ghi nhận lỗi kết nối DB nếu cần thiết
            }

            // Trình duyệt tự giữ Session["UserID"] cũ và chuyển về trang chi tiết thú cưng an toàn với "id" viết thường
            return RedirectToAction("PetDetail", "Customer", new { id = PetID });
        }
        // ══════════════════════════════════════════════
        // 3. POST: /Schedule/DeleteSchedule/{id}
        // ══════════════════════════════════════════════
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteSchedule(int id)
        {
            // Rào chắn bảo mật: Nếu chưa đăng nhập thì đá về trang Login
            if (Session["UserID"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Tìm lịch hẹn tiêm trong Database
            var schedule = db.REMINDERS_SCHEDULE.Find(id);
            if (schedule == null)
            {
                return HttpNotFound();
            }

            // Bảo mật nâng cao: Kiểm tra xem lịch này có đúng là của Pet thuộc sở hữu của User hiện tại không
            int currentUserId = Convert.ToInt32(Session["UserID"]);
            if (schedule.PETS == null || schedule.PETS.OwnerID != currentUserId)
            {
                return new HttpStatusCodeResult(System.Net.HttpStatusCode.Forbidden);
            }

            // QUY TRÌNH LOGIC: Chỉ cho phép xóa khi trạng thái là PENDING
            if (schedule.Status.Trim().ToUpper() == "PENDING")
            {
                // Cách 1: Xóa hoàn toàn khỏi cơ sở dữ liệu
                db.REMINDERS_SCHEDULE.Remove(schedule);

                // Cách 2 (Nếu muốn giữ lại lịch sử hủy): schedule.Status = "CANCELLED";

                db.SaveChanges();
            }

            // Xóa xong quay lại đúng trang chi tiết của bé thú cưng đó
            return RedirectToAction("PetDetail", "Customer", new { id = schedule.PetID });
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
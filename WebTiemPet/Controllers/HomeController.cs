using System;
using System.Web.Mvc;

namespace WebTiemPet.Controllers
{
    public class HomeController : Controller
    {
        // Khóa bộ nhớ đệm trang chủ, ép trình duyệt luôn đọc trạng thái Session mới nhất từ Server
        [HttpGet]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public ActionResult Index()
        {
            return View();
        }

        public ActionResult About()
        {
            ViewBag.Message = "Your application description page.";
            return View();
        }

        public ActionResult Contact()
        {
            ViewBag.Message = "Your contact page.";
            return View();
        }
    }
}
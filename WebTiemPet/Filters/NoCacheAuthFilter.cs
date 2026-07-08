using System.Web.Mvc;

namespace WebTiemPet.Filters
{
    public class NoCacheAuthFilter : ActionFilterAttribute
    {
        public override void OnResultExecuted(ResultExecutedContext filterContext)
        {
            // Ép trình duyệt KHÔNG cache bất kỳ trang nào
            filterContext.HttpContext.Response.Cache.SetCacheability(
                System.Web.HttpCacheability.NoCache);
            filterContext.HttpContext.Response.Cache.SetNoStore();
            filterContext.HttpContext.Response.Cache.SetExpires(
                System.DateTime.UtcNow.AddDays(-1));
            filterContext.HttpContext.Response.AppendHeader(
                "Pragma", "no-cache");

            base.OnResultExecuted(filterContext);
        }
    }
}
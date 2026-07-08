using System;
using System.Data.Entity; // Sử dụng Entity Framework 6 đời cũ
using Microsoft.AspNet.Identity.EntityFramework; // Thư viện Identity cho .NET Framework

namespace Vaccine.Data
{
    // Kế thừa IdentityDbContext để tự động tạo/quản lý các bảng User, Role cũ
    public class AppDbContext : IdentityDbContext<IdentityUser>
    {
        // Thay chữ "PetVaccinationDB" thành CHÍNH XÁC cái tên nằm trong thuộc tính name="..." 
        // của thẻ <connectionStrings> trong file Web.config của bạn.
        // Thông thường, khi kéo thả .edmx, tên của nó sẽ là "PetVaccinationDBEntities" hoặc tương tự.
        public AppDbContext() : base("name=PetVaccinationDBEntities")
        {
        }

        public static AppDbContext Create()
        {
            return new AppDbContext();
        }

        // Mẹo: Bạn KHÔNG cần khai báo các bảng DbSet<Pet>, DbSet<User> ở đây nữa.
        // Mọi việc truy vấn dữ liệu thú cưng, lịch tiêm... bạn cứ dùng file `Model1.Context.cs` cũ cho khỏe.
        // File AppDbContext này sinh ra CHỈ để phục vụ tính năng Đăng Nhập / Đăng Ký của Identity thôi.
    }
}
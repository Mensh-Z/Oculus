using FinalGraduationProject.Data;
using FinalGraduationProject.Data.ViewModels;
using FinalGraduationProject.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace FinalGraduationProject.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;

        private readonly Dictionary<string, Dictionary<string, string>> _departmentSubjects = new()
        {
            { "CS", new Dictionary<string, string> { { "AI", "CS101" }, { "OS", "CS202" }, { "Graphics", "CS303" }, { "Compilers", "CS404" }, { "Algorithms", "CS505" } } },
            { "IS", new Dictionary<string, string> { { "Database", "IS101" }, { "Analysis", "IS202" }, { "E-Commerce", "IS303" }, { "Data Mining", "IS404" }, { "Decision Support", "IS505" } } },
            { "IT", new Dictionary<string, string> { { "Networking", "IT101" }, { "Cloud", "IT202" }, { "Security", "IT303" }, { "Web", "IT404" }, { "IoT", "IT505" } } },
            { "AI", new Dictionary<string, string> { { "ML", "AI101" }, { "Neural", "AI202" }, { "Robotics", "AI303" }, { "Vision", "AI404" }, { "NLP", "AI505" } } },
            { "DS", new Dictionary<string, string> { { "Visualization", "DS101" }, { "Big Data", "DS202" }, { "Stats", "DS303" }, { "R-Prog", "DS404" }, { "Engineering", "DS505" } } }
        };

        public AdminController(ApplicationDbContext context, IEmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View("~/Views/Admin/Login.cshtml", new AdminLoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(AdminLoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View("~/Views/Admin/Login.cshtml", model);

            var admin = await _context.Admins.FirstOrDefaultAsync(a => a.AuthorizedEmail == model.Email);

            if (admin == null || string.IsNullOrEmpty(admin.PasswordHash) || !BCrypt.Net.BCrypt.Verify(model.Password, admin.PasswordHash))
            {
                model.StatusMessage = "Error: Invalid admin credentials.";
                return View("~/Views/Admin/Login.cshtml", model);
            }

            string otpCode = new Random().Next(100000, 999999).ToString();

            admin.OTPCode = otpCode;
            admin.OTPExpiration = DateTime.Now.AddSeconds(60);

            await _context.SaveChangesAsync();

            await _emailService.SendEmailAsync(
                admin.AuthorizedEmail,
                "Admin Verification Code",
                $"<h3>Your verification code is: {otpCode}</h3>"
            );

            return RedirectToAction("VerifyOTP", new { adminId = admin.AdminId });
        }

        [HttpGet]
        public async Task<IActionResult> VerifyOTP(int adminId)
        {
            var admin = await _context.Admins.FindAsync(adminId);

            if (admin == null)
                return RedirectToAction("Login", "Account");

            if (admin.OTPExpiration == null || admin.OTPExpiration < DateTime.Now)
            {
                string otpCode = new Random().Next(100000, 999999).ToString();

                admin.OTPCode = otpCode;
                admin.OTPExpiration = DateTime.Now.AddSeconds(60);

                await _context.SaveChangesAsync();

                await _emailService.SendEmailAsync(
                    admin.AuthorizedEmail,
                    "Admin Verification Code",
                    $"<h3>Your verification code is: {otpCode}</h3>"
                );
            }

            ViewBag.OTPExpirationTime = admin.OTPExpiration?.ToString("yyyy-MM-ddTHH:mm:ss");
            return View("~/Views/Admin/VerifyOTP.cshtml",
                new VerifyOTPViewModel { AdminId = adminId });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOTP(VerifyOTPViewModel model)
        {
            var admin = await _context.Admins.FindAsync(model.AdminId);

            if (admin != null &&
                admin.OTPCode == model.OTPCode &&
                admin.OTPExpiration > DateTime.Now)
            {
                admin.OTPCode = null;
                admin.OTPExpiration = null;

                await _context.SaveChangesAsync();

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, admin.AuthorizedEmail ?? ""),
                    new Claim(ClaimTypes.Email, admin.AuthorizedEmail ?? ""),
                    new Claim(ClaimTypes.Role, "Admin")
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity)
                );

                return RedirectToAction("ListDoctors", "Management");
            }

            ViewBag.OTPExpirationTime = admin?.OTPExpiration?.ToString("yyyy-MM-ddTHH:mm:ss");
            model.StatusMessage = "Error: Code expired or incorrect.";
            return View("~/Views/Admin/VerifyOTP.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> ResendOTP(int adminId)
        {
            var admin = await _context.Admins.FindAsync(adminId);

            if (admin == null)
                return RedirectToAction("Login");

            string otpCode = new Random().Next(100000, 999999).ToString();

            admin.OTPCode = otpCode;
            admin.OTPExpiration = DateTime.Now.AddSeconds(60);

            await _context.SaveChangesAsync();

            await _emailService.SendEmailAsync(
                admin.AuthorizedEmail,
                "New Verification Code",
                $"<h3>Your new OTP code is: {otpCode}</h3>"
            );

            return RedirectToAction("VerifyOTP", new { adminId = admin.AdminId });
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> SelectExam()
        {
            var email = User.FindFirstValue(ClaimTypes.Email);

            var doctorProfile = await _context.DoctorProfiles
                .Include(p => p.Account)
                .FirstOrDefaultAsync(p => p.Account != null && p.Account.Email == email);

            if (doctorProfile == null)
                return RedirectToAction("Login", "Account");

            ViewBag.Department = doctorProfile.Department;

            ViewBag.Subjects =
                _departmentSubjects.ContainsKey(doctorProfile.Department)
                ? _departmentSubjects[doctorProfile.Department]
                : new Dictionary<string, string>();

            return View("~/Views/Admin/SelectExam.cshtml");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SelectExam(string subjectName, string subjectCode, string doctorDept)
        {
            if (string.IsNullOrEmpty(doctorDept))
            {
                var email = User.FindFirstValue(ClaimTypes.Email);

                var profile = await _context.DoctorProfiles
                    .Include(p => p.Account)
                    .FirstOrDefaultAsync(p => p.Account != null && p.Account.Email == email);

                doctorDept = profile?.Department ?? "";
            }

            if (!string.IsNullOrEmpty(doctorDept) &&
                _departmentSubjects.ContainsKey(doctorDept) &&
                _departmentSubjects[doctorDept].ContainsKey(subjectName) &&
                _departmentSubjects[doctorDept][subjectName] == subjectCode)
            {
                HttpContext.Session.SetString("SelectedSubjectName", subjectName);
                HttpContext.Session.SetString("SelectedSubjectCode", subjectCode);

                return RedirectToAction("LiveMonitor", "Supervisor");
            }

            TempData["ErrorMessage"] = "Error: The selected subject or code does not match your department.";
            return RedirectToAction("SelectExam");
        }
    }
}
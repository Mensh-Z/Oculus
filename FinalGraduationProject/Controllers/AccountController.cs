using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinalGraduationProject.Data;
using FinalGraduationProject.Data.ViewModels;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using FinalGraduationProject.Services;
using System.Collections.Generic;
using System.Threading.Tasks;
using System;

namespace FinalGraduationProject.Controllers
{
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;

        public AccountController(ApplicationDbContext context, IEmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction("SelectExam", "Admin");
            }
            return View(new LoginViewModel());
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            string email = model.Email.Trim().ToLower();

            var admin = await _context.Admins
                .FirstOrDefaultAsync(a => a.AuthorizedEmail.ToLower() == email);

            if (admin != null && !string.IsNullOrEmpty(admin.PasswordHash) &&
                BCrypt.Net.BCrypt.Verify(model.Password, admin.PasswordHash))
            {
                return RedirectToAction("VerifyOTP", "Admin", new { adminId = admin.AdminId });
            }

            var account = await _context.DoctorAccounts
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Email.ToLower() == email);

            if (account == null || !BCrypt.Net.BCrypt.Verify(model.Password, account.PasswordHash))
            {
                model.ErrorMessage = "Invalid Email or Password.";
                return View(model);
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, account.DoctorId.ToString()),
                new Claim(ClaimTypes.Name, account.Email),
                new Claim(ClaimTypes.Email, account.Email),
                new Claim(ClaimTypes.Role, "Supervisor")
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

            var authProperties = new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(6),
                AllowRefresh = true
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                authProperties);

            return RedirectToAction("SelectExam", "Admin");
        }

        [HttpGet]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(string email)
        {
            if (string.IsNullOrEmpty(email)) return View();

            var account = await _context.DoctorAccounts
                .FirstOrDefaultAsync(a => a.Email.ToLower() == email.ToLower());

            if (account != null)
            {
                var token = Guid.NewGuid().ToString();

                var resetLink = Url.Action(
                    "ResetPassword",
                    "Account",
                    new { token = token, email = account.Email },
                    Request.Scheme);

                await _emailService.SendEmailAsync(
                    account.Email,
                    "Reset Your Password",
                    $"<h3>You requested a password reset</h3><p>Please click the link below:</p><a href='{resetLink}'>Reset Password</a>");
            }

            ViewBag.Message = "If your email is registered, a reset link has been sent.";
            return View();
        }

        [HttpGet]
        public IActionResult ResetPassword(string token, string email)
        {
            if (token == null || email == null)
                return RedirectToAction("Login");

            return View(new ResetPasswordViewModel
            {
                Token = token,
                Email = email
            });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var account = await _context.DoctorAccounts
                .FirstOrDefaultAsync(a => a.Email == model.Email);

            if (account != null)
            {
                account.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);

                _context.Update(account);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Password reset successfully.";

                return RedirectToAction("Login");
            }

            return View("Error");
        }
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", "Account");
        }
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}
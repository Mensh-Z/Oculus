using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinalGraduationProject.Data;
using FinalGraduationProject.Data.Models;
using FinalGraduationProject.Data.ViewModels;
using Microsoft.AspNetCore.Authorization;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace FinalGraduationProject.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ManagementController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ManagementController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> ListDoctors()
        {
            var doctorsList = await _context.DoctorProfiles
                .Include(p => p.Account)
                .Select(profile => new DoctorViewModel
                {
                    DoctorId = profile.DoctorId,
                    Fname = profile.Fname,
                    Lname = profile.Lname,
                    Department = profile.Department,
                    PhoneNumber = profile.PhoneNumber,
                    Account = profile.Account
                })
                .ToListAsync();

            return View(doctorsList);
        }

        [HttpGet]
        public IActionResult AddDoctor()
        {
            ViewBag.Departments = new List<string> { "CS", "IS", "IT", "AI", "DS" };
            return View(new AddDoctorViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddDoctor(AddDoctorViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Departments = new List<string> { "CS", "IS", "IT", "AI", "DS" };
                return View(model);
            }

            if (await _context.DoctorAccounts.AnyAsync(a => a.Email == model.Email))
            {
                ModelState.AddModelError("Email", "Error: An account with this email already exists.");
                ViewBag.Departments = new List<string> { "CS", "IS", "IT", "AI", "DS" };
                return View(model);
            }

            var profile = new DoctorProfile
            {
                Fname = model.Fname,
                Lname = model.Lname,
                Age = model.Age,
                Address = model.Address,
                Department = model.Department,
                PhoneNumber = model.PhoneNumber,
                AddedByAdminId = 1
            };

            var account = new DoctorAccount
            {
                Email = model.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password),
                IsActive = true
            };

            profile.Account = account;
            _context.DoctorProfiles.Add(profile);
            await _context.SaveChangesAsync();

            TempData["SuccessDoctorName"] = profile.Fname;
            return View(new AddDoctorViewModel());
        }

        [HttpGet]
        public async Task<IActionResult> EditDoctor(int id)
        {
            var profile = await _context.DoctorProfiles
                .Include(p => p.Account)
                .FirstOrDefaultAsync(p => p.DoctorId == id);

            if (profile == null) return NotFound();

            ViewBag.Departments = new List<string> { "CS", "IS", "IT", "AI", "DS" };
            var model = new EditDoctorViewModel
            {
                DoctorId = profile.DoctorId,
                Fname = profile.Fname,
                Lname = profile.Lname,
                Email = profile.Account?.Email ?? "",
                Department = profile.Department,
                PhoneNumber = profile.PhoneNumber,
                Address = profile.Address
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditDoctor(EditDoctorViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Departments = new List<string> { "CS", "IS", "IT", "AI", "DS" };
                return View(model);
            }

            var profile = await _context.DoctorProfiles
                .Include(p => p.Account)
                .FirstOrDefaultAsync(p => p.DoctorId == model.DoctorId);

            if (profile == null) return NotFound();

            profile.Fname = model.Fname;
            profile.Lname = model.Lname;
            profile.Department = model.Department;
            profile.PhoneNumber = model.PhoneNumber;
            profile.Address = model.Address;

            if (profile.Account != null)
            {
                profile.Account.Email = model.Email;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Data updated successfully!";
            return RedirectToAction(nameof(ListDoctors));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDoctor(int id)
        {
            var profile = await _context.DoctorProfiles
                .Include(p => p.Account)
                .FirstOrDefaultAsync(p => p.DoctorId == id);

            if (profile != null)
            {
                if (profile.Account != null)
                {
                    _context.DoctorAccounts.Remove(profile.Account);
                }

                _context.DoctorProfiles.Remove(profile);

                await _context.SaveChangesAsync();
                TempData["DeleteSuccess"] = "Doctor deleted successfully.";
            }

            return RedirectToAction(nameof(ListDoctors));
        }
    }
}
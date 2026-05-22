using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinalGraduationProject.Data;
using FinalGraduationProject.Data.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
using FinalGraduationProject.Services;
using Microsoft.AspNetCore.SignalR;
using FinalGraduationProject.Hubs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace FinalGraduationProject.Controllers
{
    [Authorize(Roles = "Supervisor")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class SupervisorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AIConsumerService _aiService;
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly IWebHostEnvironment _environment;

        public SupervisorController(ApplicationDbContext context, AIConsumerService aiService, IHubContext<NotificationHub> hubContext, IWebHostEnvironment environment)
        {
            _context = context;
            _aiService = aiService;
            _hubContext = hubContext;
            _environment = environment;
        }

        private bool IsAuthorizedAndSelected()
        {
            return User.Identity.IsAuthenticated && !string.IsNullOrEmpty(HttpContext.Session.GetString("SelectedSubjectName"));
        }

        #region AI Real-Time Detection
        [HttpPost]
        public async Task<IActionResult> DetectCheating(IFormFile? frame)
        {
            if (!IsAuthorizedAndSelected()) return Unauthorized();
            if (frame == null || frame.Length == 0) return BadRequest("No frame received.");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userId, out int doctorId)) return BadRequest("Invalid Doctor ID.");

            string folder = Path.Combine(_environment.WebRootPath, "images", "violations");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            string fileName = $"{Guid.NewGuid()}.jpg";
            string filePath = Path.Combine(folder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await frame.CopyToAsync(stream);
            }
            string dbImagePath = "/images/violations/" + fileName;

            using var ms = new MemoryStream();
            await frame.CopyToAsync(ms);
            var imageBytes = ms.ToArray();

            var aiResult = await _aiService.DetectCheatingAsync(imageBytes);

            if (aiResult != null)
            {
                if (aiResult.phone_detected || aiResult.face_count > 1 || aiResult.face_count == 0)
                {
                    string vType = aiResult.phone_detected ? "MobilePhone" : (aiResult.face_count == 0 ? "NoFace" : "OralCheating");

                    var report = new ViolationReport
                    {
                        DoctorId = doctorId,
                        ViolationType = vType,
                        Timestamp = DateTime.Now,
                        Details = $"AI Analysis: {vType} | Detection Details: {(vType == "OralCheating" ? "Potential verbal communication" : vType)}",
                        ExamType = HttpContext.Session.GetString("SelectedSubjectName") ?? "Live Session",
                        ConfidenceScore = 0.95,
                        CameraStreamId = 1,
                        ImagePath = dbImagePath
                    };

                    _context.ViolationReports.Add(report);
                    await _context.SaveChangesAsync();

                    await _hubContext.Clients.All.SendAsync("ReceiveViolation", "Student", vType);

                    return Json(new { success = true, isViolation = true, type = vType, reportId = report.LogId });
                }
            }
            return Json(new { success = true, isViolation = false });
        }

        [HttpPost]
        public async Task<IActionResult> UploadViolationVideo(IFormFile? videoFile, int reportId)
        {
            if (!IsAuthorizedAndSelected()) return Unauthorized();
            if (videoFile == null || videoFile.Length == 0) return BadRequest("No video received.");

            var report = await _context.ViolationReports.FindAsync(reportId);
            if (report == null) return NotFound("Report not found.");

            string folder = Path.Combine(_environment.WebRootPath, "videos", "violations");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            string fileName = $"vid_{reportId}.webm";
            string filePath = Path.Combine(folder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await videoFile.CopyToAsync(stream);
            }

            return Ok(new { success = true, path = "/videos/violations/" + fileName });
        }
        #endregion

        #region Live Proctoring
        public async Task<IActionResult> LiveMonitor()
        {
            if (!IsAuthorizedAndSelected()) return RedirectToAction("Login", "Account");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userId, out int doctorId)) return Unauthorized();

            var streams = await _context.CameraStreams.Where(c => c.DoctorId == doctorId).ToListAsync();

            if (streams == null || !streams.Any())
            {
                streams = new List<CameraStream>
                {
                    new CameraStream
                    {
                        CameraId = 999,
                        CameraName = "Integrated Laptop Cam",
                        StreamUrl = "Local_Default",
                        IsActive = true,
                        DoctorId = doctorId
                    }
                };
            }

            ViewBag.SubjectName = HttpContext.Session.GetString("SelectedSubjectName") ?? "N/A";
            return View(streams);
        }
        #endregion

        #region Dashboard & Analytics
        public async Task<IActionResult> Index(string examType = "Current Session")
        {
            if (!IsAuthorizedAndSelected()) return RedirectToAction("Login", "Account");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userId, out int doctorId)) return RedirectToAction("Login", "Account");

            string currentSubject = HttpContext.Session.GetString("SelectedSubjectName") ?? "N/A";

            ViewBag.ExamType = examType;
            ViewBag.SubjectName = currentSubject;

            var profile = await _context.DoctorProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.DoctorId == doctorId);

            var violationsQuery = _context.ViolationReports.AsNoTracking().Where(r => r.DoctorId == doctorId);

            if (examType == "Current Session")
            {
                violationsQuery = violationsQuery.Where(r => r.ExamType == currentSubject);
            }
            else if (examType != "Full Academic History")
            {
                violationsQuery = violationsQuery.Where(r => r.ExamType == currentSubject && r.Details != null && r.Details.Contains(examType.Replace(" Analysis", "")));
            }

            var violations = await violationsQuery.ToListAsync();

            ViewBag.TotalReports = violations.Count;
            ViewBag.OralCheatingCount = violations.Count(v => v.ViolationType == "OralCheating");
            ViewBag.PhoneCount = violations.Count(v => v.ViolationType == "MobilePhone");
            ViewBag.NoFaceCount = violations.Count(v => v.ViolationType == "NoFace");
            ViewBag.OtherCount = violations.Count - (ViewBag.OralCheatingCount + ViewBag.PhoneCount + ViewBag.NoFaceCount);

            return View(profile);
        }
        #endregion

        #region Reports & Evidence
        public async Task<IActionResult> Evidence(int? openLogId)
        {
            if (!IsAuthorizedAndSelected()) return RedirectToAction("Login", "Account");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userId, out int doctorId)) return Unauthorized();

            string currentSubject = HttpContext.Session.GetString("SelectedSubjectName") ?? "";

            var query = _context.ViolationReports.AsNoTracking()
                .Where(r => r.DoctorId == doctorId && r.ExamType == currentSubject);

            if (openLogId.HasValue)
            {
                query = query.Where(r => r.LogId == openLogId.Value);
                ViewBag.IsSingleView = true;
                ViewBag.OpenLogId = openLogId;
            }

            var violations = await query.OrderByDescending(r => r.Timestamp).ToListAsync();

            ViewBag.SubjectName = currentSubject;
            return View(violations);
        }

        public async Task<IActionResult> MyReports()
        {
            if (!IsAuthorizedAndSelected()) return RedirectToAction("Login", "Account");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userId, out int doctorId)) return Unauthorized();

            string currentSubject = HttpContext.Session.GetString("SelectedSubjectName") ?? "";

            var reports = await _context.ViolationReports.AsNoTracking()
                .Where(r => r.DoctorId == doctorId && r.ExamType == currentSubject)
                .OrderByDescending(r => r.Timestamp)
                .ToListAsync();

            return View(reports);
        }

        public async Task<IActionResult> Details(int id)
        {
            if (!IsAuthorizedAndSelected()) return RedirectToAction("Login", "Account");
            var report = await _context.ViolationReports.AsNoTracking().FirstOrDefaultAsync(m => m.LogId == id);
            if (report == null) return NotFound();
            return View(report);
        }

        public async Task<IActionResult> DownloadViolationPDF(int id)
        {
            if (!IsAuthorizedAndSelected()) return Unauthorized();
            var report = await _context.ViolationReports.AsNoTracking().FirstOrDefaultAsync(m => m.LogId == id);
            if (report == null) return NotFound();

            return new Rotativa.AspNetCore.ViewAsPdf("Details", report)
            {
                FileName = $"Violation_Report_{id}.pdf",
                PageSize = Rotativa.AspNetCore.Options.Size.A4
            };
        }
        #endregion
    }
}
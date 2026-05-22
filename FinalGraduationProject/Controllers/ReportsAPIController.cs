using Microsoft.AspNetCore.Mvc;
using FinalGraduationProject.Data;
using FinalGraduationProject.Data.Models;
using System.Threading.Tasks;
using System;
using System.IO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Linq;

namespace FinalGraduationProject.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ReportsAPIController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public ReportsAPIController(ApplicationDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        [HttpPost("SubmitAlert")]
        public async Task<IActionResult> SubmitAlert([FromForm] int? doctorId, [FromForm] int cameraId, [FromForm] string violationType, [FromForm] string examType, IFormFile image)
        {
            try
            {
                string? dbImagePath = null;

                if (image != null && image.Length > 0)
                {
                    string folder = Path.Combine(_environment.WebRootPath, "images", "violations");
                    if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                    string fileName = Guid.NewGuid().ToString() + Path.GetExtension(image.FileName);
                    string filePath = Path.Combine(folder, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await image.CopyToAsync(stream);
                    }
                    dbImagePath = "/images/violations/" + fileName;
                }

                try
                {
                    var report = new ViolationReport
                    {
                        DoctorId = doctorId ?? 300,
                        AdminId = null,

                        CameraStreamId = cameraId != 0 ? cameraId : 16,

                        ViolationType = violationType ?? "MobilePhone",
                        ExamType = examType ?? "Final Exam",
                        ImagePath = dbImagePath,
                        Timestamp = DateTime.Now,
                        ConfidenceScore = 0.98
                    };

                    _context.ViolationReports.Add(report);
                    await _context.SaveChangesAsync();

                    return Ok(new
                    {
                        success = true,
                        logId = report.LogId,
                        message = "Violation saved successfully",
                        savedPath = dbImagePath
                    });
                }
                catch (Exception dbEx)
                {
                    return Ok(new
                    {
                        success = false,
                        error = "Database Save Error",
                        detail = dbEx.InnerException?.Message ?? dbEx.Message,
                        savedPath = dbImagePath
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }
    }
}
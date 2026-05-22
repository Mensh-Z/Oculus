using System.Diagnostics;
using FinalGraduationProject.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using FinalGraduationProject.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using System.Linq;
using FinalGraduationProject.Data.Models;

namespace FinalGraduationProject.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        [AllowAnonymous]
        public IActionResult Index()
        {
            return RedirectToAction(nameof(LiveFeed));
        }


        [AllowAnonymous]
        public IActionResult LiveFeed()
        {
            return View();
        }

        [AllowAnonymous]
        public async Task<IActionResult> Reports()
        {
            var reports = await _context.ViolationReports
                                        .OrderByDescending(r => r.Timestamp)
                                        .ToListAsync();

            return View(reports);
        }

        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
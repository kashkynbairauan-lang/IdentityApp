using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IdentityApp.Models;
using IdentityApp.Data;
using Microsoft.AspNetCore.Hosting;
using System.IO;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;

namespace IdentityApp.Controllers
{
    [Authorize]
    public class StudentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;
        private const int PageSize = 5;
        private const long MaxFileSize = 2 * 1024 * 1024;
        private static readonly string[] AllowedExt = { ".jpg", ".jpeg", ".png" };

        public StudentsController(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        public async Task<IActionResult> Index(string? searchString, int pageNumber = 1)
        {
            var query = _context.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(searchString))
            {
                searchString = searchString.Trim();
                query = query.Where(s => s.FirstName.Contains(searchString) || s.LastName.Contains(searchString) || s.Specialty.Contains(searchString));
            }
            pageNumber = Math.Max(pageNumber, 1);
            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            var students = await query.OrderBy(s => s.Id).Skip((pageNumber - 1) * PageSize).Take(PageSize).ToListAsync();

            return View(new StudentIndexViewModel { Students = students, SearchString = searchString, PageNumber = pageNumber, TotalPages = totalPages });
        }

        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ApplicationUser model, IFormFile? ProfileImage)
        {
            if (string.IsNullOrWhiteSpace(model.FirstName) || string.IsNullOrWhiteSpace(model.LastName) || string.IsNullOrWhiteSpace(model.Specialty))
                ModelState.AddModelError("", "Барлық өрістерді толтырыңыз.");

            string? imagePath = null;
            string? fullPhysicalPath = null;

            if (ProfileImage is { Length: > 0 })
            {
                var ext = Path.GetExtension(ProfileImage.FileName).ToLowerInvariant();
                if (!AllowedExt.Contains(ext)) ModelState.AddModelError("ProfileImage", "Тек .jpg, .jpeg, .png рұқсат етілген.");
                if (ProfileImage.Length > MaxFileSize) ModelState.AddModelError("ProfileImage", "Файл өлшемі 2 МБ-тан аспауы керек.");

                if (ModelState.IsValid)
                {
                    using var stream = ProfileImage.OpenReadStream();
                    var header = new byte[4];
                    await stream.ReadAsync(header, 0, 4);
                    bool isJpg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                    bool isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
                    if (!isJpg && !isPng) ModelState.AddModelError("ProfileImage", "Файл мазмұны шынайы сурет емес.");
                }
            }

            if (!ModelState.IsValid) return View(model);

            if (ProfileImage is { Length: > 0 })
            {
                var uploads = Path.Combine(_env.WebRootPath, "uploads");
                Directory.CreateDirectory(uploads);
                var newName = Guid.NewGuid() + Path.GetExtension(ProfileImage.FileName);
                fullPhysicalPath = Path.Combine(uploads, newName);
                using var stream = new FileStream(fullPhysicalPath, FileMode.Create);
                await ProfileImage.CopyToAsync(stream);
                imagePath = "/uploads/" + newName;
            }

            var student = new ApplicationUser
            {
                UserName = model.FirstName + "_" + Guid.NewGuid().ToString().Substring(0, 4),
                FirstName = model.FirstName,
                LastName = model.LastName,
                Specialty = model.Specialty,
                ProfileImagePath = imagePath
            };

            try
            {
                _context.Users.Add(student);
                await _context.SaveChangesAsync();
            }
            catch (Exception)
            {
                if (fullPhysicalPath != null && System.IO.File.Exists(fullPhysicalPath)) System.IO.File.Delete(fullPhysicalPath);
                throw;
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (id == null) return NotFound();
            var student = await _context.Users.FindAsync(id);
            if (student == null) return NotFound();
            return View(student);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, ApplicationUser model, IFormFile? ProfileImage)
        {
            var student = await _context.Users.FindAsync(id);
            if (student == null) return NotFound();

            student.FirstName = model.FirstName;
            student.LastName = model.LastName;
            student.Specialty = model.Specialty;

            string? newPhysicalPath = null;
            string? oldImagePath = student.ProfileImagePath;

            if (ProfileImage is { Length: > 0 })
            {
                var ext = Path.GetExtension(ProfileImage.FileName).ToLowerInvariant();
                if (!AllowedExt.Contains(ext)) ModelState.AddModelError("ProfileImage", "Тек .jpg, .jpeg, .png рұқсат етілген.");
                if (ProfileImage.Length > MaxFileSize) ModelState.AddModelError("ProfileImage", "Файл өлшемі 2 МБ-тан аспауы керек.");

                if (ModelState.IsValid)
                {
                    using var stream = ProfileImage.OpenReadStream();
                    var header = new byte[4];
                    await stream.ReadAsync(header, 0, 4);
                    bool isJpg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                    bool isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
                    if (!isJpg && !isPng) ModelState.AddModelError("ProfileImage", "Файл мазмұны шынайы сурет емес.");
                }
            }

            if (!ModelState.IsValid) return View(model);

            if (ProfileImage is { Length: > 0 })
            {
                var uploads = Path.Combine(_env.WebRootPath, "uploads");
                Directory.CreateDirectory(uploads);
                var newName = Guid.NewGuid() + Path.GetExtension(ProfileImage.FileName);
                newPhysicalPath = Path.Combine(uploads, newName);
                using var stream = new FileStream(newPhysicalPath, FileMode.Create);
                await ProfileImage.CopyToAsync(stream);
                student.ProfileImagePath = "/uploads/" + newName;
            }

            await _context.SaveChangesAsync();

            if (newPhysicalPath != null && !string.IsNullOrEmpty(oldImagePath))
            {
                var oldPath = Path.Combine(_env.WebRootPath, oldImagePath.TrimStart('/'));
                if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var student = await _context.Users.FindAsync(id);
            if (student != null)
            {
                var imgPath = string.IsNullOrEmpty(student.ProfileImagePath) ? null : Path.Combine(_env.WebRootPath, student.ProfileImagePath.TrimStart('/'));

                _context.Users.Remove(student);
                await _context.SaveChangesAsync();

                if (imgPath != null && System.IO.File.Exists(imgPath)) System.IO.File.Delete(imgPath);
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
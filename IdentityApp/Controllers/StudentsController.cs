using IdentityApp.Data;
using IdentityApp.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityApp.Controllers
{
    public class StudentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;

        private const int PageSize = 5;
        private const long MaxFileSize = 2 * 1024 * 1024; // 2 МБ
        private static readonly string[] AllowedExt = { ".jpg", ".jpeg", ".png" };

        public StudentsController(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // 1. Іздеу және Пагинация
        public async Task<IActionResult> Index(string? searchString, int pageNumber = 1)
        {
            var query = _context.Users.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(searchString))
            {
                searchString = searchString.Trim();
                query = query.Where(s =>
                    s.FirstName.Contains(searchString) ||
                    s.LastName.Contains(searchString) ||
                    s.Specialty.Contains(searchString));
            }

            pageNumber = Math.Max(pageNumber, 1);
            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);

            var students = await query
                .OrderBy(s => s.Id)
                .Skip((pageNumber - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            return View(new StudentIndexViewModel
            {
                Students = students,
                SearchString = searchString,
                PageNumber = pageNumber,
                TotalPages = totalPages
            });
        }

        // 2. Қосу бетін ашу (GET)
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // 3. Қосу және Файлды қауіпсіз жүктеу (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ApplicationUser model, IFormFile? ProfileImage)
        {
            if (string.IsNullOrWhiteSpace(model.FirstName) || string.IsNullOrWhiteSpace(model.LastName) || string.IsNullOrWhiteSpace(model.Specialty))
            {
                ModelState.AddModelError("", "Барлық өрістерді толтырыңыз.");
            }

            if (ProfileImage is { Length: > 0 })
            {
                var ext = Path.GetExtension(ProfileImage.FileName).ToLowerInvariant();
                if (!AllowedExt.Contains(ext))
                {
                    ModelState.AddModelError("ProfileImage", "Тек .jpg, .jpeg, .png рұқсат етілген.");
                }

                if (ProfileImage.Length > MaxFileSize)
                {
                    ModelState.AddModelError("ProfileImage", "Файл өлшемі 2 МБ-тан аспауы керек.");
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string? imagePath = null;
            if (ProfileImage is { Length: > 0 })
            {
                var uploads = Path.Combine(_env.WebRootPath, "uploads");
                Directory.CreateDirectory(uploads); // Бума жоқ болса құру

                var newName = Guid.NewGuid() + Path.GetExtension(ProfileImage.FileName);
                var fullPath = Path.Combine(uploads, newName);

                using var stream = new FileStream(fullPath, FileMode.Create);
                await ProfileImage.CopyToAsync(stream);

                imagePath = "/uploads/" + newName;
            }

            var student = new ApplicationUser
            {
                UserName = model.FirstName + "_" + Guid.NewGuid().ToString().Substring(0, 4), // Identity үшін міндетті
                FirstName = model.FirstName,
                LastName = model.LastName,
                Specialty = model.Specialty,
                ProfileImagePath = imagePath
            };

            _context.Users.Add(student);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}
using System.Collections.Generic;

namespace IdentityApp.Models
{
    public class StudentIndexViewModel
    {
        public List<ApplicationUser> Students { get; set; } = new();
        public string? SearchString { get; set; }
        public int PageNumber { get; set; }
        public int TotalPages { get; set; }
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;
    }
}
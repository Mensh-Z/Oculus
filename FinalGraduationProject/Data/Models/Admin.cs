using System;
using System.ComponentModel.DataAnnotations;

namespace FinalGraduationProject.Data.Models
{
    public class Admin
    {
        [Key]
        public int AdminId { get; set; }

        [Required]
        [MaxLength(50)]
        public string Username { get; set; } = "SuperAdmin";

        [Required]
        [MaxLength(100)]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(100)]
        public string AuthorizedEmail { get; set; } = string.Empty;

        public string? OTPCode { get; set; }

        public DateTime? OTPExpiration { get; set; }

        public static Admin InitialAdmin()
        {
            return new Admin
            {
                AdminId = 1,
                Username = "SuperAdmin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("AdminP@ss"),
                AuthorizedEmail = "FGraduationProject@gmail.com"
            };
        }
    }
}
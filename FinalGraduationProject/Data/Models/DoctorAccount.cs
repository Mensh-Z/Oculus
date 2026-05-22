using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FinalGraduationProject.Data.Models
{
    public class DoctorAccount
    {
        [Key]
        public int DoctorId { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(100)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string PasswordHash { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        [ForeignKey("DoctorId")]
        public DoctorProfile? Profile { get; set; }
    }
}
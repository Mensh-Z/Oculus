using System.ComponentModel.DataAnnotations;

namespace FinalGraduationProject.Data.Models
{
    public class Doctor
    {
        [Key]
        public int DoctorId { get; set; }

        [Required, MaxLength(50)]
        public string Fname { get; set; } = string.Empty; 

        [Required, MaxLength(50)]
        public string Lname { get; set; } = string.Empty;

        [Required]
        public int Age { get; set; }

        [Required, MaxLength(100)]
        public string Address { get; set; } = string.Empty; 

        [Required, MaxLength(100)]
        public string Department { get; set; } = string.Empty;

        [MaxLength(20)]
        public string PhoneNumber { get; set; } = string.Empty; 

        [Required, EmailAddress, MaxLength(100)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string PasswordHash { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        [Required]
        public int AddedByAdminId { get; set; }

    }
}
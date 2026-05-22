using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema; 
namespace FinalGraduationProject.Data.Models 
{
    public class CameraStream
    {
        [Key]
        public int CameraId { get; set; }

        [Required]
        public string CameraName { get; set; }

        [Required]
        public string StreamUrl { get; set; }

        public bool IsActive { get; set; }

        // ربط الكاميرا بالدكتور
        public int DoctorId { get; set; }

        [ForeignKey("DoctorId")]
        public virtual DoctorProfile Doctor { get; set; }
    }
}
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FinalGraduationProject.Data.Models
{
    public class ViolationReport
    {
        [Key]
        public int LogId { get; set; }

        public int? AdminId { get; set; }

        public int? DoctorId { get; set; }

        [Required]
        public int CameraStreamId { get; set; }

        [Required]
        [MaxLength(50)]
        public string ViolationType { get; set; } = string.Empty;

        public double ConfidenceScore { get; set; }

        public DateTime Timestamp { get; set; } = DateTime.Now;

        public string? ImagePath { get; set; }
        public string? ExamType { get; set; }

        [MaxLength(500)] 
        public string? Details { get; set; }

        public virtual Admin? Admin { get; set; }

        [ForeignKey("DoctorId")]
        public virtual DoctorProfile? Doctor { get; set; }
    }
}
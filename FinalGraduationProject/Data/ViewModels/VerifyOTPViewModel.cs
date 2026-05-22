using System.ComponentModel.DataAnnotations;

namespace FinalGraduationProject.Data.ViewModels
{
    public class VerifyOTPViewModel
    {
        [Required]
        public int AdminId { get; set; }

        [Required(ErrorMessage = "OTP code is required.")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "OTP must be 6 digits.")]
        [Display(Name = "One-Time Code (OTP)")]
        public string OTPCode { get; set; } = string.Empty;

        public string StatusMessage { get; set; } = string.Empty;
    }
}
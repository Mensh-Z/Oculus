using System.ComponentModel.DataAnnotations;
using FinalGraduationProject.Data.Models;

namespace FinalGraduationProject.Data.ViewModels
{
    public class DoctorViewModel
    {
        public int DoctorId { get; set; }

        public string Fname { get; set; } = string.Empty;
        public string Lname { get; set; } = string.Empty;

        public string Department { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;

        public DoctorAccount? Account { get; set; }
    }
}
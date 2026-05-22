namespace FinalGraduationProject.Data.Models
{
    public class AIResponse
    {
        public int face_count { get; set; }
        public bool phone_detected { get; set; }
        public string violation_level { get; set; }
        public string status { get; set; }
    }
}

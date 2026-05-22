using System.Net.Http.Headers;
using Newtonsoft.Json;
using System.Text;

namespace FinalGraduationProject.Services
{
    public class AIResponse
    {
        public int face_count { get; set; }
        public bool phone_detected { get; set; }
        public string violation_level { get; set; }
        public string status { get; set; }
    }

    public class AIConsumerService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<AIConsumerService> _logger;

        public AIConsumerService(HttpClient httpClient, ILogger<AIConsumerService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<AIResponse?> DetectCheatingAsync(byte[] imageBytes)
        {
            try
            {
                using var content = new MultipartFormDataContent();
                var imageContent = new ByteArrayContent(imageBytes);
                imageContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/jpeg");

                content.Add(imageContent, "file", "frame.jpg");

                var response = await _httpClient.PostAsync("http://127.0.0.1:8000/detect", content);

                if (response.IsSuccessStatusCode)
                {
                    var jsonString = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<AIResponse>(jsonString);
                }
                else
                {
                    _logger.LogWarning($"AI Server returned error: {response.StatusCode}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error communicating with AI Server: {ex.Message}");
                return null;
            }
        }
    }
}
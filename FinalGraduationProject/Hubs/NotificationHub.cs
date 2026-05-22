using Microsoft.AspNetCore.SignalR;

namespace FinalGraduationProject.Hubs 
{
    public class NotificationHub : Hub
    {
        public async Task SendViolation(string user, string message)
        {
            await Clients.All.SendAsync("ReceiveViolation", user, message);
        }
    }
}
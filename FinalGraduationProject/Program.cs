using FinalGraduationProject.Data;
using FinalGraduationProject.Data.Models;
using FinalGraduationProject.Services;
using FinalGraduationProject.Hubs; 
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Rotativa.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddTransient<IEmailService, EmailService>();

builder.Services.AddHttpClient<AIConsumerService>();
builder.Services.AddControllersWithViews();

builder.Services.AddSignalR();

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(6);
        options.SlidingExpiration = true;

        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax; // تسمح بتبادل التوكن بسلاسة
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // تتكيف مع http أو https
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

RotativaConfiguration.Setup(app.Environment.WebRootPath, "Rotativa");

app.MapHub<NotificationHub>("/notificationHub");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    context.Database.EnsureCreated();

    var adminEmail = "FGraduationProject@gmail.com";
    var adminPassword = "AdminP@ss";

    var existingAdmin = context.Admins
        .FirstOrDefault(a => a.AuthorizedEmail == adminEmail);

    var hashedPassword = BCrypt.Net.BCrypt.HashPassword(adminPassword);

    if (existingAdmin == null)
    {
        context.Admins.Add(new Admin
        {
            AuthorizedEmail = adminEmail,
            PasswordHash = hashedPassword
        });
    }
    else
    {
        existingAdmin.PasswordHash = hashedPassword;
    }

    context.SaveChanges();
}

app.Run();
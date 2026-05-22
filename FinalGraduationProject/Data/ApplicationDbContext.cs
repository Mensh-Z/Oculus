using Microsoft.EntityFrameworkCore;
using FinalGraduationProject.Data.Models;

namespace FinalGraduationProject.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options) { }

        public DbSet<DoctorProfile> DoctorProfiles { get; set; }
        public DbSet<DoctorAccount> DoctorAccounts { get; set; }
        public DbSet<CameraStream> CameraStreams { get; set; }
        public DbSet<ViolationReport> ViolationReports { get; set; }
        public DbSet<Admin> Admins { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<DoctorProfile>()
                .HasOne<Admin>()
                .WithMany()
                .HasForeignKey(d => d.AddedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DoctorProfile>()
                .HasOne(p => p.Account)
                .WithOne(a => a.Profile)
                .HasForeignKey<DoctorAccount>(a => a.DoctorId);

            modelBuilder.Entity<Admin>().HasData(Admin.InitialAdmin());
        }
    }
}
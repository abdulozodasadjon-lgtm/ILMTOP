using ILMTOP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<EducationCenter> Centers => Set<EducationCenter>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<StudentResult> StudentResults => Set<StudentResult>();
    public DbSet<CenterApplication> CenterApplications => Set<CenterApplication>();
    public DbSet<CenterTeacherMembership> CenterTeacherMemberships => Set<CenterTeacherMembership>();
    public DbSet<CenterStudentEnrollment> CenterStudentEnrollments => Set<CenterStudentEnrollment>();
    public DbSet<StudentParentRequest> StudentParentRequests => Set<StudentParentRequest>();
    public DbSet<AdminRoleApplication> AdminRoleApplications => Set<AdminRoleApplication>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.Property(x => x.NameRu).HasMaxLength(120).IsRequired();
            entity.Property(x => x.NameTj).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(140).IsRequired();
            entity.HasData(SeedData.Categories);
        });

        modelBuilder.Entity<EducationCenter>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.District);
            entity.HasIndex(x => x.Category);
            entity.HasIndex(x => x.OwnerId);
            entity.Property(x => x.Id).HasMaxLength(100);
            entity.Property(x => x.Name).HasMaxLength(180).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(120).IsRequired();
            entity.Property(x => x.District).HasMaxLength(100).IsRequired();
            entity.Property(x => x.MinPrice).HasPrecision(10, 2);
            entity.Property(x => x.Phone).HasMaxLength(16);
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.TelegramChatId).HasMaxLength(64);
            entity.Property(x => x.Image).HasMaxLength(500);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.OwnerId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasData(SeedData.Centers);
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Phone).IsUnique();
            entity.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(16).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Property(x => x.Gender).HasConversion<string>().HasMaxLength(12).HasDefaultValue(Gender.Unspecified);
            entity.HasIndex(x => x.ParentId);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<StudentResult>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.StudentId, x.ResultDate });
            entity.HasIndex(x => x.CenterId);
            entity.Property(x => x.Subject).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Score).HasPrecision(8, 2);
            entity.Property(x => x.MaxScore).HasPrecision(8, 2);
            entity.Property(x => x.ResultDate).HasColumnType("date");
            entity.Property(x => x.Period).HasMaxLength(80);
            entity.Property(x => x.Comment).HasMaxLength(1000);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<EducationCenter>()
                .WithMany()
                .HasForeignKey(x => x.CenterId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CenterApplication>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ApplicantId, x.Status });
            entity.Property(x => x.ExistingCenterId).HasMaxLength(100);
            entity.Property(x => x.ProposedName).HasMaxLength(180);
            entity.Property(x => x.ProposedCategory).HasMaxLength(120);
            entity.Property(x => x.ProposedDistrict).HasMaxLength(100);
            entity.Property(x => x.ProposedAddress).HasMaxLength(240);
            entity.Property(x => x.ProposedLandmark).HasMaxLength(180);
            entity.Property(x => x.ProposedAge).HasMaxLength(80);
            entity.Property(x => x.ProposedPhone).HasMaxLength(16);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.ReviewNote).HasMaxLength(1000);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ApplicantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ReviewedById)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<EducationCenter>()
                .WithMany()
                .HasForeignKey(x => x.ExistingCenterId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CenterTeacherMembership>(entity =>
        {
            entity.HasKey(x => new { x.CenterId, x.TeacherId });
            entity.HasIndex(x => new { x.TeacherId, x.Status });
            entity.Property(x => x.CenterId).HasMaxLength(100);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<EducationCenter>()
                .WithMany()
                .HasForeignKey(x => x.CenterId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ReviewedById)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CenterStudentEnrollment>(entity =>
        {
            entity.HasKey(x => new { x.CenterId, x.StudentId });
            entity.HasIndex(x => new { x.StudentId, x.Status });
            entity.Property(x => x.CenterId).HasMaxLength(100);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<EducationCenter>()
                .WithMany()
                .HasForeignKey(x => x.CenterId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentParentRequest>(entity =>
        {
            entity.HasKey(x => new { x.StudentId, x.ParentId });
            entity.HasIndex(x => new { x.ParentId, x.Status });
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AdminRoleApplication>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ApplicantId, x.Status });
            entity.Property(x => x.Note).HasMaxLength(1000);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.ReviewNote).HasMaxLength(1000);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ApplicantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ReviewedById)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Lead>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.PromoCode).IsUnique();
            entity.HasIndex(x => x.CenterId);
            entity.HasIndex(x => x.CreatedAt);
            entity.Property(x => x.PromoCode).HasMaxLength(10).IsRequired();
            entity.Property(x => x.CenterId).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Course).HasMaxLength(160).IsRequired();
            entity.Property(x => x.ParentName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Comment).HasMaxLength(1000);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<EducationCenter>()
                .WithMany()
                .HasForeignKey(x => x.CenterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Review>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.CenterId, x.AuthorId }).IsUnique();
            entity.HasIndex(x => new { x.CenterId, x.CreatedAt });
            entity.Property(x => x.CenterId).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Text).HasMaxLength(Review.MaxTextLength);
            entity.ToTable(table => table.HasCheckConstraint("CK_Reviews_Rating", "\"Rating\" BETWEEN 1 AND 5"));
            entity.HasOne<EducationCenter>()
                .WithMany()
                .HasForeignKey(x => x.CenterId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

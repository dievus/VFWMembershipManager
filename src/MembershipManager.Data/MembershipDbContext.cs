using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public class MembershipDbContext : DbContext
{
    private readonly string _databasePath;

    public MembershipDbContext(string databasePath)
    {
        _databasePath = databasePath;
    }

    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberDocument> MemberDocuments => Set<MemberDocument>();
    public DbSet<DuesRate> DuesRates => Set<DuesRate>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite($"Data Source={_databasePath}");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasIndex(x => x.Username).IsUnique();
            entity.Property(x => x.Username).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.PasswordHash).IsRequired();
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
            entity.Ignore(x => x.RoleName);
            entity.Ignore(x => x.IsStaff);
            entity.Ignore(x => x.IsOfficer);
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.HasIndex(x => x.LocalMemberNumber).IsUnique();
            entity.Property(x => x.LocalMemberNumber).HasMaxLength(32).IsRequired();
            entity.Property(x => x.FirstName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.LastName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.NationalMemberNumber).HasMaxLength(64);
            entity.Property(x => x.StreetAddress).HasMaxLength(200);
            entity.Property(x => x.City).HasMaxLength(80);
            entity.Property(x => x.State).HasMaxLength(32);
            entity.Property(x => x.PostalCode).HasMaxLength(20);
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.Email).HasMaxLength(120);
            entity.Property(x => x.BranchOfService).HasMaxLength(80);
            entity.HasOne(x => x.Sponsor)
                .WithMany()
                .HasForeignKey(x => x.SponsorId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.Ignore(x => x.FullName);
        });

        modelBuilder.Entity<MemberDocument>(entity =>
        {
            entity.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
            entity.Property(x => x.StoredFileName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.UploadedBy).HasMaxLength(128);
            entity.HasOne(x => x.Member)
                .WithMany(x => x.Documents)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DuesRate>(entity =>
        {
            entity.HasIndex(x => x.Type).IsUnique();
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.AnnualAmount).HasPrecision(10, 2);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.Property(x => x.Amount).HasPrecision(10, 2);
            entity.Property(x => x.Method).HasConversion<string>().HasMaxLength(16);
            entity.Property(x => x.RecordedBy).HasMaxLength(128);
            entity.HasOne(x => x.Member)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.HasKey(x => x.Key);
            entity.Property(x => x.Key).HasMaxLength(64);
            entity.Property(x => x.Value).HasMaxLength(256).IsRequired();
        });

        modelBuilder.Entity<ActivityLog>(entity =>
        {
            entity.Property(x => x.Username).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.OccurredAt);
        });
    }
}

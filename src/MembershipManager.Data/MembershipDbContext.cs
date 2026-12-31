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
    public DbSet<SocialSponsorship> SocialSponsorships => Set<SocialSponsorship>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<InventoryVendor> InventoryVendors => Set<InventoryVendor>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<InventoryOrder> InventoryOrders => Set<InventoryOrder>();
    public DbSet<InventoryOrderLine> InventoryOrderLines => Set<InventoryOrderLine>();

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
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            entity.Ignore(x => x.RoleName);
            entity.Ignore(x => x.IsStaff);
            entity.Ignore(x => x.IsOfficer);
            entity.Ignore(x => x.IsCanteenManager);
            entity.Ignore(x => x.CanUseDesktop);
            entity.Ignore(x => x.CanManageInventory);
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

        modelBuilder.Entity<SocialSponsorship>(entity =>
        {
            entity.HasIndex(x => new { x.SponsorId, x.Year });
            entity.HasIndex(x => new { x.SponsorId, x.SocialMemberId, x.Year }).IsUnique();
            entity.HasOne<Member>()
                .WithMany()
                .HasForeignKey(x => x.SponsorId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Member>()
                .WithMany()
                .HasForeignKey(x => x.SocialMemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ActivityLog>(entity =>
        {
            entity.Property(x => x.Username).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.OccurredAt);
        });

        modelBuilder.Entity<InventoryVendor>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.ContactName).HasMaxLength(120);
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.Email).HasMaxLength(120);
            entity.Property(x => x.TypicalOrderDay).HasMaxLength(32);
            entity.Property(x => x.Notes).HasMaxLength(500);
        });

        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.HasIndex(x => x.Sku).IsUnique();
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Unit).HasConversion<string>().HasMaxLength(16);
            entity.Property(x => x.OnHand).HasPrecision(10, 2);
            entity.Property(x => x.ParLevel).HasPrecision(10, 2);
            entity.Property(x => x.ReorderPoint).HasPrecision(10, 2);
            entity.Property(x => x.UnitCost).HasPrecision(10, 2);
            entity.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.Ignore(x => x.IsLowStock);
            entity.Ignore(x => x.SuggestedOrderQty);
            entity.Ignore(x => x.CategoryName);
            entity.Ignore(x => x.UnitName);
        });

        modelBuilder.Entity<InventoryMovement>(entity =>
        {
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
            entity.Property(x => x.Quantity).HasPrecision(10, 2);
            entity.Property(x => x.OnHandAfter).HasPrecision(10, 2);
            entity.Property(x => x.Notes).HasMaxLength(500);
            entity.Property(x => x.RecordedBy).HasMaxLength(128);
            entity.HasOne(x => x.Item)
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InventoryOrder>(entity =>
        {
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(x => x.Notes).HasMaxLength(500);
            entity.Ignore(x => x.StatusName);
            entity.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Lines)
                .WithOne(x => x.Order)
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InventoryOrderLine>(entity =>
        {
            entity.Property(x => x.SuggestedQty).HasPrecision(10, 2);
            entity.Property(x => x.OrderQty).HasPrecision(10, 2);
            entity.HasOne(x => x.Item)
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

namespace MembershipManager.Data;

public class UserAccount
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public AccountRole Role { get; set; } = AccountRole.Officer;
    public DateTime CreatedAt { get; set; }

    public string RoleName => MembershipLabels.RoleName(Role);
    public bool IsStaff => Role == AccountRole.Staff;
    public bool IsOfficer => Role == AccountRole.Officer;
    public bool IsCanteenManager => Role == AccountRole.CanteenManager;
    public bool CanUseDesktop => IsOfficer || IsCanteenManager;
    public bool CanManageInventory => IsOfficer || IsCanteenManager;
}

public class Member
{
    public int Id { get; set; }
    public string LocalMemberNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public MembershipType Type { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Active;
    public DateTime JoinDate { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public string? NationalMemberNumber { get; set; }
    public string? StreetAddress { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? BranchOfService { get; set; }
    public int? SponsorId { get; set; }
    public Member? Sponsor { get; set; }
    public bool IsLifeMember { get; set; }
    public bool IsGrandfathered { get; set; }
    public DateTime? GrandfatheredGrantedOn { get; set; }
    public bool DuesUnpaid { get; set; }
    public bool AddedInApp { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<Payment> Payments { get; set; } = new();
    public List<MemberDocument> Documents { get; set; } = new();

    public string FullName => $"{FirstName} {LastName}".Trim();
}

public class MemberDocument
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member? Member { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime UploadedAt { get; set; }
    public string? UploadedBy { get; set; }
}

public class DuesRate
{
    public int Id { get; set; }
    public MembershipType Type { get; set; }
    public decimal AnnualAmount { get; set; }
}

public class Payment
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member? Member { get; set; }
    public DateTime PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public string? Notes { get; set; }
    public string? RecordedBy { get; set; }
    public bool IsNewMembership { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AppSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class SocialSponsorship
{
    public int Id { get; set; }
    public int SponsorId { get; set; }
    public int SocialMemberId { get; set; }
    public DateTime AssignedAt { get; set; }
    public int Year { get; set; }
}

public class ActivityLog
{
    public int Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public int? UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public int? MemberId { get; set; }
}

public class InventoryVendor
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? TypicalOrderDay { get; set; }
    public string? Notes { get; set; }

    public override string ToString() => Name;
}

public class InventoryItem
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public InventoryCategory Category { get; set; } = InventoryCategory.Other;
    public InventoryUnit Unit { get; set; } = InventoryUnit.Each;
    public decimal OnHand { get; set; }
    public decimal ParLevel { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal UnitCost { get; set; }
    public int? VendorId { get; set; }
    public InventoryVendor? Vendor { get; set; }
    public bool Active { get; set; } = true;
    public DateTime UpdatedAt { get; set; }

    public bool IsLowStock => Active && OnHand <= ReorderPoint;
    public decimal SuggestedOrderQty => Math.Max(ParLevel - OnHand, 0);
    public string CategoryName => MembershipLabels.CategoryName(Category);
    public string UnitName => MembershipLabels.UnitName(Unit);
}

public class InventoryMovement
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public InventoryItem? Item { get; set; }
    public DateTime OccurredAt { get; set; }
    public InventoryMovementKind Kind { get; set; }
    public decimal Quantity { get; set; }
    public decimal OnHandAfter { get; set; }
    public string? Notes { get; set; }
    public string? RecordedBy { get; set; }
}

public class InventoryOrder
{
    public int Id { get; set; }
    public int VendorId { get; set; }
    public InventoryVendor? Vendor { get; set; }
    public DateTime CreatedAt { get; set; }
    public InventoryOrderStatus Status { get; set; } = InventoryOrderStatus.Draft;
    public string? Notes { get; set; }
    public List<InventoryOrderLine> Lines { get; set; } = new();
    public string StatusName => MembershipLabels.OrderStatusName(Status);
}

public class InventoryOrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public InventoryOrder? Order { get; set; }
    public int ItemId { get; set; }
    public InventoryItem? Item { get; set; }
    public decimal SuggestedQty { get; set; }
    public decimal OrderQty { get; set; }
}

public static class InventoryRules
{
    public static bool IsLowStock(InventoryItem item) => item.Active && item.OnHand <= item.ReorderPoint;

    public static decimal SuggestedOrderQty(InventoryItem item) => Math.Max(item.ParLevel - item.OnHand, 0);
}

public static class ActivityVisibility
{
    public static bool VisibleTo(UserAccount? user, ActivityLog log) =>
        user?.IsCanteenManager != true ||
        log.Action.StartsWith("Inventory", StringComparison.OrdinalIgnoreCase);
}

public static class ActivityActor
{
    private static readonly AsyncLocal<UserAccount?> CurrentUser = new();

    public static UserAccount? DesktopUser { get; set; }

    public static UserAccount? User
    {
        get => CurrentUser.Value ?? DesktopUser;
        set => CurrentUser.Value = value;
    }
}

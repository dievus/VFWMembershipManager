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
    public bool IsOfficer => Role != AccountRole.Staff;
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

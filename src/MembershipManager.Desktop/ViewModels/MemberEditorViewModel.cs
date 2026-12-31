using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class MemberEditorViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly int _memberId;
    private int? _originalSponsorId;
    private bool _periodTouched;
    private readonly HashSet<int> _removedDocumentIds = new();
    private IReadOnlyList<SponsorOption> _allSponsors = [];

    public MemberEditorViewModel(AppServices services, int? memberId)
    {
        _services = services;
        _memberId = memberId ?? 0;
        TypeOptions = Enum.GetValues<MembershipType>().Select(t => new OptionItem<MembershipType>(t, MembershipLabels.TypeName(t))).ToList();
        StatusOptions = Enum.GetValues<MemberStatus>().Select(s => new OptionItem<MemberStatus>(s, MembershipLabels.StatusName(s))).ToList();
        MethodOptions = Enum.GetValues<PaymentMethod>().Select(m => new OptionItem<PaymentMethod>(m, MembershipLabels.MethodName(m))).ToList();
        SelectedType = TypeOptions[0];
        SelectedStatus = StatusOptions[0];
        SelectedMethod = MethodOptions[0];
        JoinDate = DateTime.Today;
        IsNew = _memberId == 0;
        Title = IsNew ? "Add member" : "Edit member";
        Load();
    }

    public bool IsNew { get; }
    public string Title { get; }
    public IReadOnlyList<OptionItem<MembershipType>> TypeOptions { get; }
    public IReadOnlyList<OptionItem<MemberStatus>> StatusOptions { get; }
    public IReadOnlyList<OptionItem<PaymentMethod>> MethodOptions { get; }
    public bool Saved { get; private set; }
    public event EventHandler? CloseRequested;

    [ObservableProperty] private string localMemberNumber = "Assigned on save";
    [ObservableProperty] private string firstName = string.Empty;
    [ObservableProperty] private string lastName = string.Empty;
    [ObservableProperty] private OptionItem<MembershipType> selectedType = null!;
    [ObservableProperty] private OptionItem<MemberStatus> selectedStatus = null!;
    [ObservableProperty] private DateTime joinDate;
    [ObservableProperty] private DateTime periodStart;
    [ObservableProperty] private DateTime periodEnd;
    [ObservableProperty] private string nationalMemberNumber = string.Empty;
    [ObservableProperty] private string streetAddress = string.Empty;
    [ObservableProperty] private string city = string.Empty;
    [ObservableProperty] private string state = string.Empty;
    [ObservableProperty] private string postalCode = string.Empty;
    [ObservableProperty] private string phone = string.Empty;
    [ObservableProperty] private string email = string.Empty;
    private bool _formattingPhone;
    [ObservableProperty] private DateTime? dateOfBirth;
    [ObservableProperty] private string branchOfService = string.Empty;
    [ObservableProperty] private ObservableCollection<SponsorOption> sponsors = new();
    [ObservableProperty] private SponsorOption? selectedSponsor;
    [ObservableProperty] private string sponsorSearch = string.Empty;
    [ObservableProperty] private string notes = string.Empty;
    [ObservableProperty] private bool showNationalNumber;
    [ObservableProperty] private bool showSponsor;
    [ObservableProperty] private bool showBranch;
    [ObservableProperty] private bool showLifeMember;
    [ObservableProperty] private bool isLifeMember;
    [ObservableProperty] private bool showGrandfathered;
    [ObservableProperty] private bool isGrandfathered;
    [ObservableProperty] private bool recordOpeningPayment;
    [ObservableProperty] private string openingAmount = "0.00";
    [ObservableProperty] private OptionItem<PaymentMethod> selectedMethod = null!;
    [ObservableProperty] private string duesHint = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private ObservableCollection<PaymentRow> payments = new();
    [ObservableProperty] private ObservableCollection<ApplicationDocumentItem> applications = new();
    [ObservableProperty] private ApplicationDocumentItem? selectedApplication;

    partial void OnSponsorSearchChanged(string value) => ApplySponsorFilter();

    partial void OnPhoneChanged(string value)
    {
        if (_formattingPhone)
        {
            return;
        }

        var formatted = ContactRules.FormatPhoneInput(value);
        if (formatted == value)
        {
            return;
        }

        _formattingPhone = true;
        Phone = formatted;
        _formattingPhone = false;
    }

    partial void OnSelectedTypeChanged(OptionItem<MembershipType> value)
    {
        ShowNationalNumber = MembershipRules.RequiresNationalNumber(value.Value);
        ShowSponsor = MembershipRules.RequiresSponsor(value.Value);
        ShowBranch = MembershipRules.IsVeteranType(value.Value) || value.Value == MembershipType.VfwAuxiliary;
        ShowLifeMember = MembershipRules.AllowsLifeMembership(value.Value);
        ShowGrandfathered = MembershipRules.AllowsGrandfathered(value.Value);
        if (!ShowLifeMember)
        {
            IsLifeMember = false;
        }

        if (!ShowGrandfathered)
        {
            IsGrandfathered = false;
        }

        if (IsNew && !_periodTouched)
        {
            ApplySuggestedPeriod();
        }
        else
        {
            UpdateDuesHint();
        }

        ReloadSponsors();
    }

    partial void OnIsLifeMemberChanged(bool value)
    {
        if (value)
        {
            PeriodEnd = MembershipRules.LifePeriodEnd;
            _periodTouched = true;
        }

        UpdateDuesHint();
    }

    partial void OnJoinDateChanged(DateTime value)
    {
        if (IsNew && !_periodTouched)
        {
            ApplySuggestedPeriod();
        }
    }

    [RelayCommand]
    private void UseCurrentPeriod()
    {
        _periodTouched = false;
        ApplySuggestedPeriod(DateTime.Today);
        _periodTouched = true;
    }

    [RelayCommand]
    private void MarkPeriodEdited()
    {
        _periodTouched = true;
    }

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = string.Empty;
        try
        {
            if (!decimal.TryParse(OpeningAmount, out var amount))
            {
                throw new InvalidOperationException("Enter a valid payment amount.");
            }

            var member = new Member
            {
                Id = _memberId,
                FirstName = FirstName,
                LastName = LastName,
                Type = SelectedType.Value,
                Status = SelectedStatus.Value,
                JoinDate = JoinDate,
                PeriodStart = PeriodStart,
                PeriodEnd = PeriodEnd,
                NationalMemberNumber = NationalMemberNumber,
                StreetAddress = StreetAddress,
                City = City,
                State = State,
                PostalCode = PostalCode,
                Phone = Phone,
                Email = Email,
                DateOfBirth = DateOfBirth,
                BranchOfService = BranchOfService,
                SponsorId = ShowSponsor ? SelectedSponsor?.Id : null,
                IsLifeMember = ShowLifeMember && IsLifeMember,
                IsGrandfathered = ShowGrandfathered && IsGrandfathered,
                Notes = Notes
            };

            var saved = _services.Members.Save(
                member,
                IsNew && RecordOpeningPayment,
                amount,
                SelectedMethod.Value,
                _services.CurrentUser?.DisplayName);
            _services.Applications.SaveChanges(
                saved.Id,
                Applications.Where(a => a.IsPending).Select(a => a.SourcePath),
                _removedDocumentIds,
                _services.CurrentUser?.DisplayName);
            Saved = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task AttachApplication()
    {
        ErrorMessage = string.Empty;
        var files = await AppDialogs.OpenFilesAsync(
            "Attach application",
            true,
            ("Application scans", ["pdf", "jpg", "jpeg", "png", "gif", "bmp", "tif", "tiff", "webp", "heic", "heif"]));
        if (files.Count == 0)
        {
            return;
        }

        try
        {
            foreach (var path in files)
            {
                ApplicationFiles.Validate(path);
                Applications.Add(ApplicationDocumentItem.Pending(path));
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void OpenApplication()
    {
        ErrorMessage = string.Empty;
        if (SelectedApplication is null)
        {
            ErrorMessage = "Select an application file to open.";
            return;
        }

        try
        {
            ApplicationDocumentService.Open(SelectedApplication.SourcePath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void RemoveApplication()
    {
        ErrorMessage = string.Empty;
        if (SelectedApplication is null)
        {
            ErrorMessage = "Select an application file to remove.";
            return;
        }

        if (!SelectedApplication.IsPending)
        {
            _removedDocumentIds.Add(SelectedApplication.Id);
        }

        Applications.Remove(SelectedApplication);
        SelectedApplication = null;
    }

    private void Load()
    {
        if (_memberId == 0)
        {
            ApplySuggestedPeriod();
            ReloadSponsors();
            return;
        }

        var member = _services.Members.Get(_memberId)
            ?? throw new InvalidOperationException("That member was not found.");
        LocalMemberNumber = member.LocalMemberNumber;
        FirstName = member.FirstName;
        LastName = member.LastName;
        SelectedType = TypeOptions.First(t => t.Value == member.Type);
        SelectedStatus = StatusOptions.First(s => s.Value == member.Status);
        JoinDate = member.JoinDate;
        PeriodStart = member.PeriodStart;
        PeriodEnd = member.PeriodEnd;
        NationalMemberNumber = member.NationalMemberNumber ?? string.Empty;
        StreetAddress = member.StreetAddress ?? string.Empty;
        City = member.City ?? string.Empty;
        State = member.State ?? string.Empty;
        PostalCode = member.PostalCode ?? string.Empty;
        Phone = member.Phone ?? string.Empty;
        Email = member.Email ?? string.Empty;
        DateOfBirth = member.DateOfBirth;
        BranchOfService = member.BranchOfService ?? string.Empty;
        Notes = member.Notes ?? string.Empty;
        IsLifeMember = member.IsLifeMember;
        IsGrandfathered = member.IsGrandfathered;
        _originalSponsorId = member.SponsorId;
        _periodTouched = true;
        ReloadSponsors();
        SelectedSponsor = Sponsors.FirstOrDefault(s => s.Id == member.SponsorId);
        Payments = new ObservableCollection<PaymentRow>(
            _services.Members.GetPayments(member.Id).Select(PaymentRow.From));
        Applications = new ObservableCollection<ApplicationDocumentItem>(
            _services.Applications.List(member.Id).Select(ApplicationDocumentItem.From));
        UpdateDuesHint();
    }

    private void ApplySuggestedPeriod(DateTime? asOf = null)
    {
        var quote = IsLifeMember
            ? DuesCalculator.Quote(SelectedType.Value, asOf ?? JoinDate, 0, null, isLifeMember: true)
            : _services.Payments.QuoteForNew(SelectedType.Value, asOf ?? JoinDate);
        PeriodStart = quote.PeriodStart;
        PeriodEnd = quote.PeriodEnd;
        OpeningAmount = quote.Amount.ToString("0.00");
        DuesHint = quote.Summary;
    }

    private void UpdateDuesHint()
    {
        var quote = IsLifeMember
            ? DuesCalculator.Quote(SelectedType.Value, JoinDate, 0, null, isLifeMember: true)
            : _services.Payments.QuoteForNew(SelectedType.Value, JoinDate);
        DuesHint = quote.Summary;
        if (IsNew)
        {
            OpeningAmount = quote.Amount.ToString("0.00");
        }
    }

    private void ReloadSponsors()
    {
        if (!ShowSponsor)
        {
            _allSponsors = [];
            Sponsors = new ObservableCollection<SponsorOption>();
            SelectedSponsor = null;
            SponsorSearch = string.Empty;
            return;
        }

        _allSponsors = _services.Members.GetEligibleSponsors(_memberId == 0 ? null : _memberId, _originalSponsorId);
        ApplySponsorFilter();
    }

    private void ApplySponsorFilter()
    {
        var selected = SelectedSponsor;
        var filtered = _allSponsors.Where(sponsor => MembershipManager.Data.SponsorSearch.Matches(sponsor.Label, SponsorSearch)).ToList();
        if (selected is not null && filtered.All(sponsor => sponsor.Id != selected.Id))
        {
            filtered.Insert(0, selected);
        }

        Sponsors = new ObservableCollection<SponsorOption>(filtered);
        SelectedSponsor = selected is null ? null : Sponsors.FirstOrDefault(sponsor => sponsor.Id == selected.Id);
    }
}

public sealed class OptionItem<T>
{
    public OptionItem(T value, string label)
    {
        Value = value;
        Label = label;
    }

    public T Value { get; }
    public string Label { get; }
    public override string ToString() => Label;
}

public sealed class PaymentRow
{
    public string Date { get; init; } = string.Empty;
    public DateTime PaymentDate { get; init; }
    public string Amount { get; init; } = string.Empty;
    public string Method { get; init; } = string.Empty;
    public string Period { get; init; } = string.Empty;
    public DateTime PeriodStart { get; init; }
    public string Notes { get; init; } = string.Empty;

    public static PaymentRow From(Payment payment) => new()
    {
        Date = payment.PaymentDate.ToString("MMM d, yyyy"),
        PaymentDate = payment.PaymentDate,
        Amount = payment.Amount.ToString("C"),
        Method = MembershipLabels.MethodName(payment.Method),
        Period = $"{payment.PeriodStart:MMM d, yyyy} – {payment.PeriodEnd:MMM d, yyyy}",
        PeriodStart = payment.PeriodStart,
        Notes = payment.Notes ?? string.Empty
    };
}

public sealed class ApplicationDocumentItem
{
    public int Id { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string SourcePath { get; init; } = string.Empty;
    public bool IsPending { get; init; }
    public string StatusLabel => IsPending ? "Will be saved" : "On file";

    public static ApplicationDocumentItem Pending(string path) => new()
    {
        DisplayName = Path.GetFileName(path),
        SourcePath = path,
        IsPending = true
    };

    public static ApplicationDocumentItem From(ApplicationDocumentInfo document) => new()
    {
        Id = document.Id,
        DisplayName = document.OriginalFileName,
        SourcePath = document.StoredPath,
        IsPending = false
    };
}

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Action _onSaved;

    public SettingsViewModel(AppServices services, Action onSaved)
    {
        _services = services;
        _onSaved = onSaved;
        MonthOptions = Enumerable.Range(1, 12)
            .Select(month => new OptionItem<int>(month, new DateTime(2026, month, 1).ToString("MMMM")))
            .ToList();
        ChargeModeOptions =
        [
            new OptionItem<ProrationChargeMode>(ProrationChargeMode.Half, "Half of the annual dues"),
            new OptionItem<ProrationChargeMode>(ProrationChargeMode.Percent, "Percent of the annual dues"),
            new OptionItem<ProrationChargeMode>(ProrationChargeMode.FixedAmount, "Fixed amount")
        ];
        SelectedCutoffMonth = MonthOptions[5];
        SelectedChargeMode = ChargeModeOptions[0];
        Load();
    }

    public IReadOnlyList<OptionItem<int>> MonthOptions { get; }
    public IReadOnlyList<OptionItem<ProrationChargeMode>> ChargeModeOptions { get; }

    [ObservableProperty] private string postName = string.Empty;
    [ObservableProperty] private string postRate = "0.00";
    [ObservableProperty] private string auxiliaryRate = "0.00";
    [ObservableProperty] private string associateRate = "0.00";
    [ObservableProperty] private string socialRate = "0.00";
    [ObservableProperty] private bool prorationEnabled = true;
    [ObservableProperty] private OptionItem<int> selectedCutoffMonth = null!;
    [ObservableProperty] private string cutoffDay = "30";
    [ObservableProperty] private OptionItem<ProrationChargeMode> selectedChargeMode = null!;
    [ObservableProperty] private string prorationPercent = "50";
    [ObservableProperty] private string prorationFixedAmount = "0.00";
    [ObservableProperty] private bool proratePost;
    [ObservableProperty] private bool prorateAuxiliary;
    [ObservableProperty] private bool prorateAssociate = true;
    [ObservableProperty] private bool prorateSocial = true;
    [ObservableProperty] private ObservableCollection<UserAccount> officers = new();
    [ObservableProperty] private UserAccount? selectedOfficer;
    [ObservableProperty] private string newDisplayName = string.Empty;
    [ObservableProperty] private string newUsername = string.Empty;
    [ObservableProperty] private string newPassword = string.Empty;
    [ObservableProperty] private string currentPassword = string.Empty;
    [ObservableProperty] private string changedPassword = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;

    [RelayCommand]
    private void Load()
    {
        PostName = _services.Settings.GetPostName();
        var rates = _services.Settings.GetRates();
        PostRate = rates.GetValueOrDefault(MembershipType.VfwPost).ToString("0.00");
        AuxiliaryRate = rates.GetValueOrDefault(MembershipType.VfwAuxiliary).ToString("0.00");
        AssociateRate = rates.GetValueOrDefault(MembershipType.Associate).ToString("0.00");
        SocialRate = rates.GetValueOrDefault(MembershipType.Social).ToString("0.00");
        var proration = _services.Settings.GetProration();
        ProrationEnabled = proration.Enabled;
        SelectedCutoffMonth = MonthOptions.FirstOrDefault(m => m.Value == proration.CutoffMonth) ?? MonthOptions[5];
        CutoffDay = proration.CutoffDay.ToString();
        SelectedChargeMode = ChargeModeOptions.FirstOrDefault(m => m.Value == proration.ChargeMode) ?? ChargeModeOptions[0];
        ProrationPercent = proration.Percent.ToString("0.##");
        ProrationFixedAmount = proration.FixedAmount.ToString("0.00");
        ProratePost = proration.Types.Contains(MembershipType.VfwPost);
        ProrateAuxiliary = proration.Types.Contains(MembershipType.VfwAuxiliary);
        ProrateAssociate = proration.Types.Contains(MembershipType.Associate);
        ProrateSocial = proration.Types.Contains(MembershipType.Social);
        Officers = new ObservableCollection<UserAccount>(_services.Auth.ListUsers());
    }

    [RelayCommand]
    private void SaveSettings()
    {
        ErrorMessage = string.Empty;
        try
        {
            _services.Settings.SetPostName(PostName);
            _services.Settings.SetRates(new Dictionary<MembershipType, decimal>
            {
                [MembershipType.VfwPost] = ParseRate(PostRate, "VFW Post"),
                [MembershipType.VfwAuxiliary] = ParseRate(AuxiliaryRate, "VFW Auxiliary"),
                [MembershipType.Associate] = ParseRate(AssociateRate, "Associate"),
                [MembershipType.Social] = ParseRate(SocialRate, "Social")
            });
            _services.Settings.SetProration(ReadProration());
            _onSaved();
            StatusMessage = "Post name, dues amounts, and proration saved.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void AddOfficer()
    {
        ErrorMessage = string.Empty;
        try
        {
            _services.Auth.Register(NewDisplayName, NewUsername, NewPassword);
            NewDisplayName = string.Empty;
            NewUsername = string.Empty;
            NewPassword = string.Empty;
            Load();
            StatusMessage = "Officer account added.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void RemoveOfficer()
    {
        ErrorMessage = string.Empty;
        try
        {
            if (SelectedOfficer is null)
            {
                throw new InvalidOperationException("Select an officer account to remove.");
            }

            _services.Auth.RemoveUser(SelectedOfficer.Id, _services.CurrentUser?.Id ?? 0);
            Load();
            StatusMessage = "Officer account removed.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void ChangePassword()
    {
        ErrorMessage = string.Empty;
        try
        {
            if (_services.CurrentUser is null)
            {
                throw new InvalidOperationException("No officer is signed in.");
            }

            _services.Auth.ChangePassword(_services.CurrentUser.Id, CurrentPassword, ChangedPassword);
            CurrentPassword = string.Empty;
            ChangedPassword = string.Empty;
            StatusMessage = "Password updated.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private ProrationRules ReadProration()
    {
        if (!int.TryParse(CutoffDay, out var day))
        {
            throw new InvalidOperationException("Enter a valid cutoff day.");
        }

        if (!decimal.TryParse(ProrationPercent, out var percent))
        {
            throw new InvalidOperationException("Enter a valid proration percent.");
        }

        if (!decimal.TryParse(ProrationFixedAmount, out var fixedAmount))
        {
            throw new InvalidOperationException("Enter a valid prorated amount.");
        }

        var types = new HashSet<MembershipType>();
        if (ProratePost) types.Add(MembershipType.VfwPost);
        if (ProrateAuxiliary) types.Add(MembershipType.VfwAuxiliary);
        if (ProrateAssociate) types.Add(MembershipType.Associate);
        if (ProrateSocial) types.Add(MembershipType.Social);

        var rules = new ProrationRules(
            ProrationEnabled,
            SelectedCutoffMonth.Value,
            day,
            SelectedChargeMode.Value,
            percent,
            fixedAmount,
            types);
        rules.Validate();
        return rules;
    }

    private static decimal ParseRate(string value, string label)
    {
        if (!decimal.TryParse(value, out var amount) || amount < 0)
        {
            throw new InvalidOperationException($"Enter a valid dues amount for {label}.");
        }

        return amount;
    }
}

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
        AccessModeOptions =
        [
            new OptionItem<string>(NetworkSettings.LocalhostMode, "This computer only (localhost)"),
            new OptionItem<string>(NetworkSettings.NetworkMode, "Local network")
        ];
        SelectedAccessMode = AccessModeOptions[0];
        RoleOptions =
        [
            new OptionItem<AccountRole>(AccountRole.Officer, "Officer"),
            new OptionItem<AccountRole>(AccountRole.Staff, "Staff"),
            new OptionItem<AccountRole>(AccountRole.CanteenManager, "Canteen Manager")
        ];
        SelectedRole = RoleOptions[0];
        Load();
    }

    public IReadOnlyList<OptionItem<int>> MonthOptions { get; }
    public IReadOnlyList<OptionItem<ProrationChargeMode>> ChargeModeOptions { get; }
    public IReadOnlyList<OptionItem<string>> AccessModeOptions { get; }
    public IReadOnlyList<OptionItem<AccountRole>> RoleOptions { get; }

    [ObservableProperty] private string postName = string.Empty;
    [ObservableProperty] private string postRate = "0.00";
    [ObservableProperty] private string auxiliaryRate = "0.00";
    [ObservableProperty] private string associateRate = "0.00";
    [ObservableProperty] private string socialRate = "0.00";
    [ObservableProperty] private string sponsorLimitPost = string.Empty;
    [ObservableProperty] private string sponsorLimitAuxiliary = string.Empty;
    [ObservableProperty] private string sponsorLimitAssociate = string.Empty;
    [ObservableProperty] private string sponsorLimitSocial = string.Empty;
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
    [ObservableProperty] private OptionItem<AccountRole> selectedRole = null!;
    [ObservableProperty] private string currentPassword = string.Empty;
    [ObservableProperty] private string changedPassword = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private bool webUiEnabled;
    [ObservableProperty] private bool apiEnabled;
    [ObservableProperty] private OptionItem<string> selectedAccessMode = null!;
    [ObservableProperty] private string webPort = NetworkSettings.DefaultPort.ToString();
    [ObservableProperty] private string webStatus = "The web server is off.";
    [ObservableProperty] private string webUrls = string.Empty;
    public ObservableCollection<PluginToggle> Plugins { get; } = new();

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
        var sponsorship = _services.Settings.GetSponsorship();
        SponsorLimitPost = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.VfwPost));
        SponsorLimitAuxiliary = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.VfwAuxiliary));
        SponsorLimitAssociate = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.Associate));
        SponsorLimitSocial = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.Social));
        Officers = new ObservableCollection<UserAccount>(_services.Auth.ListUsers());
        var network = _services.Settings.GetNetwork();
        WebUiEnabled = network.WebUiEnabled;
        ApiEnabled = network.ApiEnabled;
        SelectedAccessMode = AccessModeOptions.FirstOrDefault(m => m.Value == network.AccessMode) ?? AccessModeOptions[0];
        WebPort = network.Port.ToString();
        RefreshWebStatus();
        LoadPlugins();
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
            _services.Settings.SetSponsorship(ReadSponsorship());
            _onSaved();
            StatusMessage = "Post name, dues amounts, proration, and Social sponsorship limits saved.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SaveNetworkAsync()
    {
        ErrorMessage = string.Empty;
        StatusMessage = "Saving network settings...";
        try
        {
            if (!int.TryParse(WebPort, out var port))
            {
                throw new InvalidOperationException("Enter a valid port.");
            }

            var settings = new NetworkSettings
            {
                WebUiEnabled = WebUiEnabled,
                ApiEnabled = ApiEnabled,
                LocalNetwork = SelectedAccessMode.Value == NetworkSettings.NetworkMode,
                Port = port
            };
            await Task.Run(() =>
            {
                _services.Settings.SetNetwork(settings);
                _services.Web.Apply();
            });
            RefreshWebStatus();
            if (!string.IsNullOrWhiteSpace(_services.Web.LastError))
            {
                throw new InvalidOperationException(_services.Web.LastError);
            }

            StatusMessage = "Network settings saved.";
        }
        catch (Exception ex)
        {
            RefreshWebStatus();
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        ErrorMessage = string.Empty;
        StatusMessage = "Checking GitHub releases...";
        try
        {
            var update = await _services.Updates.CheckAsync();
            if (update is null || !update.IsNewer)
            {
                StatusMessage = $"Version {_services.Updates.CurrentVersion} is current.";
                return;
            }

            var install = await AppDialogs.ConfirmAsync(
                update.Prompt + $"{Environment.NewLine}{Environment.NewLine}Install this update now?",
                "Update available");
            if (!install)
            {
                StatusMessage = "Update was not installed.";
                return;
            }

            StatusMessage = "Downloading the update...";
            await _services.Updates.DownloadAndApplyAsync(update);
            (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void SavePlugins()
    {
        ErrorMessage = string.Empty;
        try
        {
            foreach (var plugin in Plugins)
            {
                _services.Plugins.SetEnabled(plugin.Id, plugin.Enabled);
            }

            _onSaved();
            StatusMessage = "Plugins saved.";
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
            _services.Auth.Register(NewDisplayName, NewUsername, NewPassword, SelectedRole.Value);
            NewDisplayName = string.Empty;
            NewUsername = string.Empty;
            NewPassword = string.Empty;
            Load();
            StatusMessage = $"{MembershipLabels.RoleName(SelectedRole.Value)} account added.";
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

    private SponsorshipRules ReadSponsorship() => new(new Dictionary<MembershipType, int?>
    {
        [MembershipType.VfwPost] = SponsorshipRules.ParseLimit(SponsorLimitPost),
        [MembershipType.VfwAuxiliary] = SponsorshipRules.ParseLimit(SponsorLimitAuxiliary),
        [MembershipType.Associate] = SponsorshipRules.ParseLimit(SponsorLimitAssociate),
        [MembershipType.Social] = SponsorshipRules.ParseLimit(SponsorLimitSocial)
    });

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

    private void LoadPlugins()
    {
        Plugins.Clear();
        foreach (var plugin in _services.Plugins.List())
        {
            Plugins.Add(new PluginToggle
            {
                Id = plugin.Id,
                Name = plugin.Name,
                Enabled = plugin.Enabled
            });
        }
    }

    private void RefreshWebStatus()
    {
        WebStatus = _services.Web.StatusText;
        WebUrls = _services.Web.AccessUrls.Count == 0
            ? "No address is available while the server is off."
            : string.Join(Environment.NewLine, _services.Web.AccessUrls);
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

public partial class PluginToggle : ObservableObject
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    [ObservableProperty] private bool enabled;
}

using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class SettingsService
{
    private readonly string _databasePath;

    public SettingsService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public string GetPostName()
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.AppSettings.AsNoTracking()
            .Where(s => s.Key == DatabaseInitializer.PostNameKey)
            .Select(s => s.Value)
            .FirstOrDefault() ?? DatabaseInitializer.DefaultPostName;
    }

    public void SetPostName(string postName)
    {
        postName = postName.Trim();
        if (string.IsNullOrWhiteSpace(postName))
        {
            throw new InvalidOperationException("Enter the post name.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var setting = db.AppSettings.FirstOrDefault(s => s.Key == DatabaseInitializer.PostNameKey);
        if (setting is null)
        {
            db.AppSettings.Add(new AppSetting { Key = DatabaseInitializer.PostNameKey, Value = postName });
        }
        else
        {
            setting.Value = postName;
        }

        db.SaveChanges();
        ActivityLogService.Record(_databasePath, "Updated settings", $"Set the post name to {postName}.");
    }

    public IReadOnlyDictionary<MembershipType, decimal> GetRates()
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.DuesRates.AsNoTracking().ToDictionary(r => r.Type, r => r.AnnualAmount);
    }

    public decimal GetRate(MembershipType type)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.DuesRates.AsNoTracking()
            .Where(r => r.Type == type)
            .Select(r => r.AnnualAmount)
            .FirstOrDefault();
    }

    public void SetRates(IReadOnlyDictionary<MembershipType, decimal> rates)
    {
        using var db = new MembershipDbContext(_databasePath);
        foreach (var pair in rates)
        {
            if (pair.Value < 0)
            {
                throw new InvalidOperationException("Dues amounts cannot be negative.");
            }

            var rate = db.DuesRates.FirstOrDefault(r => r.Type == pair.Key);
            if (rate is null)
            {
                db.DuesRates.Add(new DuesRate { Type = pair.Key, AnnualAmount = decimal.Round(pair.Value, 2) });
            }
            else
            {
                rate.AnnualAmount = decimal.Round(pair.Value, 2);
            }
        }

        db.SaveChanges();
        ActivityLogService.Record(_databasePath, "Updated settings", "Updated the annual dues amounts.");
    }

    public bool AnyRateUnset()
    {
        return GetRates().Values.Any(amount => amount <= 0);
    }

    public ProrationRules GetProration()
    {
        using var db = new MembershipDbContext(_databasePath);
        var values = db.AppSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith("Proration"))
            .ToDictionary(s => s.Key, s => s.Value);
        return ProrationRules.FromStored(values);
    }

    public void SetProration(ProrationRules rules)
    {
        rules.Validate();
        using var db = new MembershipDbContext(_databasePath);
        foreach (var pair in rules.ToStored())
        {
            var setting = db.AppSettings.FirstOrDefault(s => s.Key == pair.Key);
            if (setting is null)
            {
                db.AppSettings.Add(new AppSetting { Key = pair.Key, Value = pair.Value });
            }
            else
            {
                setting.Value = pair.Value;
            }
        }

        db.SaveChanges();
        ActivityLogService.Record(_databasePath, "Updated settings", "Updated the proration rules.");
    }

    public SponsorshipRules GetSponsorship()
    {
        return new SponsorshipService(_databasePath).GetRules();
    }

    public void SetSponsorship(SponsorshipRules rules)
    {
        new SponsorshipService(_databasePath).SetRules(rules);
        ActivityLogService.Record(_databasePath, "Updated settings", "Updated the Social sponsorship limits.");
    }

    public NetworkSettings GetNetwork()
    {
        using var db = new MembershipDbContext(_databasePath);
        var values = db.AppSettings.AsNoTracking()
            .Where(s => s.Key == NetworkSettings.WebUiEnabledKey
                || s.Key == NetworkSettings.ApiEnabledKey
                || s.Key == NetworkSettings.AccessModeKey
                || s.Key == NetworkSettings.PortKey)
            .ToDictionary(s => s.Key, s => s.Value);

        var port = NetworkSettings.DefaultPort;
        if (values.TryGetValue(NetworkSettings.PortKey, out var portRaw) && int.TryParse(portRaw, out var parsedPort))
        {
            port = parsedPort;
        }

        return new NetworkSettings
        {
            WebUiEnabled = ReadBool(values, NetworkSettings.WebUiEnabledKey),
            ApiEnabled = ReadBool(values, NetworkSettings.ApiEnabledKey),
            LocalNetwork = values.TryGetValue(NetworkSettings.AccessModeKey, out var mode)
                && string.Equals(mode, NetworkSettings.NetworkMode, StringComparison.OrdinalIgnoreCase),
            Port = port is >= 1 and <= 65535 ? port : NetworkSettings.DefaultPort
        };
    }

    public void SetNetwork(NetworkSettings settings)
    {
        settings.Validate();
        using var db = new MembershipDbContext(_databasePath);
        Upsert(db, NetworkSettings.WebUiEnabledKey, settings.WebUiEnabled ? "true" : "false");
        Upsert(db, NetworkSettings.ApiEnabledKey, settings.ApiEnabled ? "true" : "false");
        Upsert(db, NetworkSettings.AccessModeKey, settings.AccessMode);
        Upsert(db, NetworkSettings.PortKey, settings.Port.ToString());
        db.SaveChanges();
        ActivityLogService.Record(_databasePath, "Updated settings", "Updated the network settings.");
    }

    private static bool ReadBool(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var raw) && bool.TryParse(raw, out var parsed) && parsed;

    private static void Upsert(MembershipDbContext db, string key, string value)
    {
        var setting = db.AppSettings.FirstOrDefault(s => s.Key == key);
        if (setting is null)
        {
            db.AppSettings.Add(new AppSetting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }
    }
}

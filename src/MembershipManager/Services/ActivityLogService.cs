using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class ActivityLogService
{
    private readonly string _databasePath;

    public ActivityLogService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public void Write(string action, string details, int? memberId = null, UserAccount? user = null)
    {
        user ??= ActivityActor.User;
        using var db = new MembershipDbContext(_databasePath);
        db.ActivityLogs.Add(new ActivityLog
        {
            OccurredAt = DateTime.Now,
            UserId = user?.Id,
            Username = user?.Username ?? string.Empty,
            DisplayName = string.IsNullOrWhiteSpace(user?.DisplayName) ? "Unknown" : user.DisplayName,
            Action = action,
            Details = details.Length <= 500 ? details : details[..500],
            MemberId = memberId
        });
        db.SaveChanges();
    }

    public IReadOnlyList<ActivityLog> Recent(int take = 300)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.ActivityLogs.AsNoTracking()
            .OrderByDescending(x => x.OccurredAt)
            .ThenByDescending(x => x.Id)
            .Take(take)
            .ToList();
    }

    public static void Record(string databasePath, string action, string details, int? memberId = null, UserAccount? user = null) =>
        new ActivityLogService(databasePath).Write(action, details, memberId, user);
}

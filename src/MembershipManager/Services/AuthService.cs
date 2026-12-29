using MembershipManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Services;

public sealed class AuthService
{
    private readonly string _databasePath;

    public AuthService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public bool HasUsers()
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.Users.Any();
    }

    public IReadOnlyList<UserAccount> ListUsers()
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.Users.AsNoTracking().OrderBy(u => u.DisplayName).ToList();
    }

    public UserAccount Register(string displayName, string username, string password, AccountRole role = AccountRole.Officer)
    {
        displayName = displayName.Trim();
        username = username.Trim();
        ValidateCredentials(displayName, username, password);

        using var db = new MembershipDbContext(_databasePath);
        var normalized = username.ToLowerInvariant();
        if (db.Users.Any(u => u.Username == normalized))
        {
            throw new InvalidOperationException("That username is already in use.");
        }

        if (!db.Users.Any())
        {
            role = AccountRole.Officer;
        }

        var user = new UserAccount
        {
            DisplayName = displayName,
            Username = normalized,
            PasswordHash = PasswordHasher.Hash(password),
            Role = role,
            CreatedAt = DateTime.Now
        };
        db.Users.Add(user);
        db.SaveChanges();
        ActivityLogService.Record(
            _databasePath,
            "Added account",
            $"Added {MembershipLabels.RoleName(user.Role)} account {user.Username}.",
            user: ActivityActor.User ?? user);
        return user;
    }

    public UserAccount? GetById(int id)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.Users.AsNoTracking().FirstOrDefault(u => u.Id == id);
    }

    public UserAccount? Login(string username, string password)
    {
        using var db = new MembershipDbContext(_databasePath);
        var normalized = username.Trim().ToLowerInvariant();
        var user = db.Users.AsNoTracking().FirstOrDefault(u => u.Username == normalized);
        if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
        {
            return null;
        }

        return user;
    }

    public void RemoveUser(int userId, int currentUserId)
    {
        using var db = new MembershipDbContext(_databasePath);
        if (userId == currentUserId)
        {
            throw new InvalidOperationException("You cannot remove the account you are signed in with.");
        }

        var user = db.Users.FirstOrDefault(u => u.Id == userId)
            ?? throw new InvalidOperationException("That account was not found.");
        if (user.Role == AccountRole.Officer && db.Users.Count(u => u.Role == AccountRole.Officer) <= 1)
        {
            throw new InvalidOperationException("At least one officer account must remain.");
        }

        var removedName = user.Username;
        var removedRole = MembershipLabels.RoleName(user.Role);
        db.Users.Remove(user);
        db.SaveChanges();
        ActivityLogService.Record(_databasePath, "Removed account", $"Removed {removedRole} account {removedName}.");
    }

    public void ChangePassword(int userId, string currentPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            throw new InvalidOperationException("The new password must be at least 6 characters.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var user = db.Users.FirstOrDefault(u => u.Id == userId)
            ?? throw new InvalidOperationException("That officer account was not found.");
        if (!PasswordHasher.Verify(currentPassword, user.PasswordHash))
        {
            throw new InvalidOperationException("The current password is incorrect.");
        }

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        db.SaveChanges();
        ActivityLogService.Record(_databasePath, "Changed password", $"Changed the password for {user.Username}.");
    }

    private static void ValidateCredentials(string displayName, string username, string password)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new InvalidOperationException("Enter the person's name.");
        }

        if (string.IsNullOrWhiteSpace(username) || username.Length < 3)
        {
            throw new InvalidOperationException("Username must be at least 3 characters.");
        }

        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            throw new InvalidOperationException("Password must be at least 6 characters.");
        }
    }
}

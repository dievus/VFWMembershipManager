namespace MembershipManager.Data;

public static class ApplicationFiles
{
    public const long MaxBytes = 25 * 1024 * 1024;

    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic", ".heif"
    };

    public const string DialogFilter =
        "Application scans (*.pdf;*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.heic;*.heif)|*.pdf;*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.heic;*.heif";

    public static void Validate(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new InvalidOperationException("That application file was not found.");
        }

        var extension = Path.GetExtension(path);
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("Attach a PDF, photo, or scan such as JPG, PNG, or TIFF.");
        }

        var size = new FileInfo(path).Length;
        if (size <= 0)
        {
            throw new InvalidOperationException("That application file is empty.");
        }

        if (size > MaxBytes)
        {
            throw new InvalidOperationException("That application file is larger than 25 MB.");
        }
    }

    public static string MemberDirectory(string databasePath, int memberId) =>
        Path.Combine(DatabasePaths.ApplicationsDirectory(databasePath), memberId.ToString());

    public static string StoredPath(string databasePath, int memberId, string storedFileName) =>
        Path.Combine(MemberDirectory(databasePath, memberId), storedFileName);
}

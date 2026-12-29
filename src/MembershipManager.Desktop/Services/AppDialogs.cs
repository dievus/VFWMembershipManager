using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MembershipManager.Views;

namespace MembershipManager.Services;

public static class AppDialogs
{
    public static Window? Owner { get; set; }

    public static async Task AlertAsync(string message, string title)
    {
        var dialog = new MessageWindow(title, message, confirm: false);
        await ShowAsync(dialog);
    }

    public static async Task<bool> ConfirmAsync(string message, string title)
    {
        var dialog = new MessageWindow(title, message, confirm: true);
        var result = await ShowAsync(dialog);
        return result == true;
    }

    public static async Task<string?> SaveFileAsync(string suggestedName, string filterName, params string[] extensions)
    {
        var owner = RequireOwner();
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            DefaultExtension = extensions.FirstOrDefault()?.TrimStart('.'),
            FileTypeChoices =
            [
                new FilePickerFileType(filterName) { Patterns = extensions.Select(NormalizePattern).ToArray() }
            ]
        });
        return file?.TryGetLocalPath();
    }

    public static async Task<IReadOnlyList<string>> OpenFilesAsync(string title, bool allowMultiple, params (string Name, string[] Extensions)[] filters)
    {
        var owner = RequireOwner();
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = allowMultiple,
            FileTypeFilter = filters.Select(filter => new FilePickerFileType(filter.Name)
            {
                Patterns = filter.Extensions.Select(NormalizePattern).ToArray()
            }).ToArray()
        });
        return files.Select(file => file.TryGetLocalPath()).Where(path => !string.IsNullOrWhiteSpace(path)).Cast<string>().ToList();
    }

    private static async Task<bool?> ShowAsync(Window dialog)
    {
        var owner = Owner;
        if (owner is { IsVisible: true })
        {
            return await dialog.ShowDialog<bool?>(owner);
        }

        var closed = new TaskCompletionSource<bool?>();
        dialog.Closed += (_, _) => closed.TrySetResult(dialog is MessageWindow message ? message.Result : null);
        dialog.Show();
        return await closed.Task;
    }

    private static Window RequireOwner() =>
        Owner ?? throw new InvalidOperationException("The application window is not ready.");

    private static string NormalizePattern(string extension) =>
        extension.StartsWith("*.", StringComparison.Ordinal) ? extension : $"*.{extension.TrimStart('.')}";
}

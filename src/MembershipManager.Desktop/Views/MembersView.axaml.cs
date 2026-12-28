using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager.Views;

public partial class MembersView : UserControl
{
    public MembersView()
    {
        InitializeComponent();
    }

    private MembersViewModel? ViewModel => DataContext as MembersViewModel;

    private async void Add_Click(object? sender, RoutedEventArgs e) => await OpenEditorAsync(null);

    private async void Edit_Click(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) == true)
        {
            await OpenEditorAsync(member.Id);
        }
        else
        {
            await AppDialogs.AlertAsync("Select a member to edit.", "Members");
        }
    }

    private async void Payment_Click(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) != true)
        {
            await AppDialogs.AlertAsync("Select a member to record a payment.", "Members");
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        var window = new PaymentWindow(ViewModel.Services, member.Id);
        if (owner is not null && await window.ShowDialog<bool>(owner))
        {
            ViewModel.Refresh();
        }
    }

    private async void Delete_Click(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) != true)
        {
            await AppDialogs.AlertAsync("Select a member to delete.", "Members");
            return;
        }

        var confirm = await AppDialogs.ConfirmAsync(
            $"Delete {member.FullName}? Payment history for this member will also be removed.",
            "Delete member");
        if (!confirm)
        {
            return;
        }

        try
        {
            ViewModel.Services.Members.Delete(member.Id);
            ViewModel.Refresh();
        }
        catch (Exception ex)
        {
            await AppDialogs.AlertAsync(ex.Message, "Delete member");
        }
    }

    private async void Grid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) == true)
        {
            await OpenEditorAsync(member.Id);
        }
    }

    private async Task OpenEditorAsync(int? memberId)
    {
        if (ViewModel is null)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        var window = new MemberEditorWindow(ViewModel.Services, memberId);
        if (owner is not null && await window.ShowDialog<bool>(owner))
        {
            ViewModel.Refresh();
        }
    }
}

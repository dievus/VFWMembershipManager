using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MembershipManager.ViewModels;

namespace MembershipManager.Views;

public partial class MembersView : UserControl
{
    public MembersView()
    {
        InitializeComponent();
    }

    private MembersViewModel? ViewModel => DataContext as MembersViewModel;

    private void Add_Click(object sender, RoutedEventArgs e) => OpenEditor(null);

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) == true)
        {
            OpenEditor(member.Id);
        }
        else
        {
            MessageBox.Show("Select a member to edit.", "Members");
        }
    }

    private void Payment_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) != true)
        {
            MessageBox.Show("Select a member to record a payment.", "Members");
            return;
        }

        var window = new PaymentWindow(ViewModel.Services, member.Id) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            ViewModel.Refresh();
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) != true)
        {
            MessageBox.Show("Select a member to delete.", "Members");
            return;
        }

        var confirm = MessageBox.Show(
            $"Delete {member.FullName}? Payment history for this member will also be removed.",
            "Delete member",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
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
            MessageBox.Show(ex.Message, "Delete member");
        }
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel?.TryGetSelected(out var member) == true)
        {
            OpenEditor(member.Id);
        }
    }

    private void OpenEditor(int? memberId)
    {
        if (ViewModel is null)
        {
            return;
        }

        var window = new MemberEditorWindow(ViewModel.Services, memberId) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
        {
            ViewModel.Refresh();
        }
    }
}

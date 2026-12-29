using System.Windows;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public bool SignedIn { get; private set; }

    public LoginWindow(AppServices services)
    {
        InitializeComponent();
        _viewModel = new LoginViewModel(services);
        DataContext = _viewModel;
        _viewModel.Succeeded += (_, _) =>
        {
            SignedIn = true;
            Close();
        };
    }

    private void Submit_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Password = PasswordBox.Password;
        _viewModel.ConfirmPassword = ConfirmPasswordBox.Password;
        _viewModel.SubmitCommand.Execute(null);
    }
}

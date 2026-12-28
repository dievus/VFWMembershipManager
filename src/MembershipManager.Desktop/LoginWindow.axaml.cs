using Avalonia.Controls;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;
    private readonly TaskCompletionSource<bool> _closed = new();

    public LoginWindow()
    {
        InitializeComponent();
        _viewModel = null!;
    }

    public LoginWindow(AppServices services)
    {
        InitializeComponent();
        _viewModel = new LoginViewModel(services);
        DataContext = _viewModel;
        _viewModel.Succeeded += (_, _) =>
        {
            _closed.TrySetResult(true);
            Close();
        };
        Closed += (_, _) => _closed.TrySetResult(false);
    }

    public Task<bool> WaitForCloseAsync() => _closed.Task;
}

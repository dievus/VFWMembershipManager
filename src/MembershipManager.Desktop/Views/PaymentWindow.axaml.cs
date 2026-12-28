using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager.Views;

public partial class PaymentWindow : Window
{
    private readonly PaymentViewModel _viewModel;
    private bool _loaded;

    public PaymentWindow()
    {
        InitializeComponent();
        _viewModel = null!;
    }

    public PaymentWindow(AppServices services, int memberId)
    {
        InitializeComponent();
        _viewModel = new PaymentViewModel(services, memberId);
        DataContext = _viewModel;
        _viewModel.CloseRequested += (_, _) => Close(_viewModel.Saved);
        Opened += (_, _) => _loaded = true;
    }

    private void Period_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_loaded)
        {
            _viewModel.MarkPeriodEditedCommand.Execute(null);
        }
    }

    private void Amount_Changed(object? sender, TextChangedEventArgs e)
    {
        if (_loaded)
        {
            _viewModel.MarkAmountEditedCommand.Execute(null);
        }
    }
}

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using MembershipManager.Services;
using MembershipManager.ViewModels;

namespace MembershipManager.Views;

public partial class MemberEditorWindow : Window
{
    private readonly MemberEditorViewModel _viewModel;
    private bool _loaded;

    public MemberEditorWindow()
    {
        InitializeComponent();
        _viewModel = null!;
    }

    public MemberEditorWindow(AppServices services, int? memberId)
    {
        InitializeComponent();
        _viewModel = new MemberEditorViewModel(services, memberId);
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
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly AppServices _services;

    public LoginViewModel(AppServices services)
    {
        _services = services;
        IsSetup = !services.Auth.HasUsers();
        Title = IsSetup ? "Create the first officer account" : "Officer sign in";
        Subtitle = IsSetup
            ? "This computer does not have an account yet. Create one to open the membership records."
            : "Sign in with your officer account.";
    }

    public bool IsSetup { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public UserAccount? SignedInUser { get; private set; }
    public event EventHandler? Succeeded;

    [ObservableProperty] private string displayName = string.Empty;
    [ObservableProperty] private string username = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private string confirmPassword = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;

    [RelayCommand]
    private void Submit()
    {
        ErrorMessage = string.Empty;
        try
        {
            if (IsSetup)
            {
                if (Password != ConfirmPassword)
                {
                    throw new InvalidOperationException("The passwords do not match.");
                }

                SignedInUser = _services.Auth.Register(DisplayName, Username, Password);
            }
            else
            {
                SignedInUser = _services.Auth.Login(Username, Password)
                    ?? throw new InvalidOperationException("Username or password is incorrect.");
            }

            _services.CurrentUser = SignedInUser;
            Succeeded?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}

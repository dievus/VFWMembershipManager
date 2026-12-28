using Avalonia.Controls;
using Avalonia.Interactivity;

namespace MembershipManager.Views;

public partial class MessageWindow : Window
{
    public bool? Result { get; private set; }

    public MessageWindow()
    {
        InitializeComponent();
    }

    public MessageWindow(string title, string message, bool confirm) : this()
    {
        Title = title;
        MessageText.Text = message;
        if (confirm)
        {
            YesButton.Content = "Yes";
            NoButton.IsVisible = true;
        }
    }

    private void Yes_Click(object? sender, RoutedEventArgs e)
    {
        Result = true;
        Close(true);
    }

    private void No_Click(object? sender, RoutedEventArgs e)
    {
        Result = false;
        Close(false);
    }
}

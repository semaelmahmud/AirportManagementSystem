using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using AirportManagement.Desktop.ViewModels;
using DevExpress.Xpf.Core;

namespace AirportManagement.Desktop.Views;

public partial class LoginWindow : ThemedWindow
{
    public LoginWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => PasswordBox.Focus();
    }

    private LoginViewModel Vm => (LoginViewModel)DataContext;

    private async void OnLogin(object sender, RoutedEventArgs e)
    {
        if (await Vm.LoginAsync(PasswordBox.Password ?? "")) DialogResult = true;
    }

    private void OnPasswordKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) OnLogin(sender, e);
    }

    private void OnDemo(object sender, RoutedEventArgs e)
    {
        Vm.Email = (string)((FrameworkElement)sender).Tag;
        PasswordBox.Password = "Airport123!";
    }
}

/// <summary>true ↔ false (meşgulken düğmeyi kapatmak için).</summary>
public class InvertBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using AirportManagement.Desktop.ViewModels;
using DevExpress.Xpf.Core;

namespace AirportManagement.Desktop.Views;

public partial class MainWindow : ThemedWindow
{
    public MainWindow()
    {
        InitializeComponent();
        // F5 = aktif ekranı yenile
        InputBindings.Add(new KeyBinding(new DevExpress.Mvvm.DelegateCommand(() => ((MainViewModel)DataContext).RefreshCommand.Execute(null)), Key.F5, ModifierKeys.None));
    }

    private void OnCloseToast(object sender, RoutedEventArgs e) => ((MainViewModel)DataContext).Toast = null;
}

/// <summary>null/boş → Collapsed, aksi halde Visible.</summary>
public class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null || value is string { Length: 0 } ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

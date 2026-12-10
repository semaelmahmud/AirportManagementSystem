using System.Data;
using System.Windows;
using System.Windows.Controls;
using AirportManagement.Desktop.Services;
using AirportManagement.Desktop.ViewModels;
using DevExpress.Xpf.Editors.Settings;
using DevExpress.Xpf.Grid;
using Microsoft.Win32;

namespace AirportManagement.Desktop.Views;

public partial class GridModuleView : UserControl
{
    public GridModuleView() => InitializeComponent();

    private GridModuleViewModel Vm => (GridModuleViewModel)DataContext;

    /// <summary>Otomatik oluşan sütunları biçimlendirir: yabancı anahtarları gizler, tarih/para biçimi verir.</summary>
    private void OnAutoGeneratingColumn(object sender, AutoGeneratingColumnEventArgs e)
    {
        var col = Vm.Table?.Columns[e.Column.FieldName];
        if (col is null) return;
        e.Column.Header = col.Caption;
        e.Column.Visible = col.ExtendedProperties[JsonTable.HiddenProperty] is not true;
        if (col.DataType == typeof(DateTime)) e.Column.EditSettings = new DateEditSettings { DisplayFormat = "dd.MM.yyyy HH:mm" };
        else if (col.DataType == typeof(decimal)) e.Column.EditSettings = new TextEditSettings { DisplayFormat = "N2", HorizontalContentAlignment = DevExpress.Xpf.Editors.Settings.EditSettingsHorizontalAlignment.Right };
        else if (col.DataType == typeof(bool)) e.Column.EditSettings = new CheckEditSettings();
    }

    private void OnExportExcel(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { FileName = $"{Vm.Title}-{DateTime.Now:yyyyMMdd-HHmm}.xlsx", Filter = "Excel (*.xlsx)|*.xlsx" };
        if (dlg.ShowDialog() != true) return;
        View.ExportToXlsx(dlg.FileName);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
    }

    private void OnPrint(object sender, RoutedEventArgs e) => View.ShowPrintPreview(Window.GetWindow(this));
}

using System.Diagnostics;
using System.IO;
using System.Windows;
using DevExpress.Xpf.Core;
using Microsoft.Win32;

namespace AirportManagement.Desktop.Services;

/// <summary>Mesaj kutuları, dosya kaydetme ve hata gösterimi.</summary>
public static class Ui
{
    public static void Info(string message, string title = "Airport Management") =>
        DXMessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(Exception ex) =>
        DXMessageBox.Show(ex is ApiException or System.Net.Http.HttpRequestException ? Friendly(ex) : ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);

    public static bool Confirm(string message) =>
        DXMessageBox.Show(message, "Onay", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static string Friendly(Exception ex) => ex switch
    {
        ApiException a => a.Message,
        System.Net.Http.HttpRequestException => "API'ye ulaşılamıyor. API'nin çalıştığından emin olun (https://localhost:7001).",
        TaskCanceledException => "İstek zaman aşımına uğradı.",
        _ => ex.Message
    };

    /// <summary>PDF/Excel dosyasını kaydeder ve varsayılan uygulamayla açar.</summary>
    public static void SaveAndOpen(byte[] content, string fileName)
    {
        var ext = Path.GetExtension(fileName);
        var dlg = new SaveFileDialog { FileName = fileName, Filter = ext == ".pdf" ? "PDF (*.pdf)|*.pdf" : ext == ".xlsx" ? "Excel (*.xlsx)|*.xlsx" : "Tümü|*.*" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllBytes(dlg.FileName, content);
        Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
    }
}

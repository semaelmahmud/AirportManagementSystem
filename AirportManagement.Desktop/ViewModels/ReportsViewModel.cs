using AirportManagement.Desktop.Services;
using DevExpress.Mvvm;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>Raporlar: sunucuda DevExpress Reporting ile üretilen PDF/Excel raporlarını indirir.</summary>
public class ReportsViewModel : ViewModelBase
{
    private readonly ApiService _api;

    public ReportsViewModel(ApiService api)
    {
        _api = api;
        ExportCommand = new AsyncCommand<string>(ExportAsync, _ => SelectedReport is not null && !IsBusy);
        SelectedReport = Reports[0];
    }

    public record ReportItem(string Key, string Title, string Description);

    public IReadOnlyList<ReportItem> Reports { get; } =
    [
        new("daily", "Günlük operasyon", "Seçilen günün uçuşları, doluluk ve gecikmeler"),
        new("passengers", "Yolcu raporu", "Dönem içindeki yolcu sayıları ve uyruk dağılımı"),
        new("revenue", "Gelir raporu", "Tahsilat, iade ve net gelir"),
        new("reservations", "Rezervasyonlar", "PNR listesi, tutar ve durum"),
        new("employees", "Personel", "Departman bazında çalışan listesi"),
        new("baggage", "Bagaj", "Bagaj durumları ve kayıp/hasar"),
    ];

    public ReportItem? SelectedReport { get => GetValue<ReportItem?>(); set => SetValue(value, () => ExportCommand.RaiseCanExecuteChanged()); }
    public DateTime From { get => GetValue<DateTime?>() ?? DateTime.Today.AddDays(-30); set => SetValue(value); }
    public DateTime To { get => GetValue<DateTime?>() ?? DateTime.Today; set => SetValue(value); }
    public bool IsBusy { get => GetValue<bool>(); private set => SetValue(value, () => ExportCommand.RaiseCanExecuteChanged()); }
    public AsyncCommand<string> ExportCommand { get; }

    private async Task ExportAsync(string? format)
    {
        if (SelectedReport is null) return;
        IsBusy = true;
        try
        {
            var file = await _api.GetFileAsync($"api/reports/export/{SelectedReport.Key}?format={format ?? "pdf"}&from={From:yyyy-MM-dd}&to={To:yyyy-MM-dd}");
            Ui.SaveAndOpen(file.Content, file.FileName);
        }
        catch (Exception ex) { Ui.Error(ex); }
        finally { IsBusy = false; }
    }
}

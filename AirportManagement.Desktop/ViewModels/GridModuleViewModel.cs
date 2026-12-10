using System.Data;
using System.Text.Json;
using AirportManagement.Desktop.Services;
using DevExpress.Mvvm;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>Bir tablo ekranındaki işlem düğmesi (ör. "Durum değiştir"). Seçili satır gerektirebilir.</summary>
public class GridAction(string caption, Func<GridModuleViewModel, DataRowView?, Task> run, bool needsRow = true, params string[] roles)
{
    public string Caption { get; } = caption;
    public bool NeedsRow { get; } = needsRow;
    public string[] Roles { get; } = roles;
    public Func<GridModuleViewModel, DataRowView?, Task> Run { get; } = run;
}

/// <summary>
/// Genel tablo modülü: Uçuşlar, rezervasyonlar, yolcular, bagaj, personel, ödemeler, kullanıcılar,
/// denetim kaydı, değerlendirmeler, öneri/şikayet, etkinlik vb. hepsi bu tek ViewModel ile çalışır.
/// Ekran: DevExpress GridControl (arama paneli, otomatik filtre satırı, gruplama, Excel'e aktarma).
/// </summary>
public class GridModuleViewModel : ViewModelBase
{
    private readonly ApiService _api;
    private readonly Func<string> _endpoint;

    public GridModuleViewModel(ApiService api, string title, string subtitle, Func<string> endpoint, IEnumerable<GridAction>? actions = null)
    {
        _api = api; _endpoint = endpoint;
        Title = title; Subtitle = subtitle;
        Actions = (actions ?? []).Where(a => a.Roles.Length == 0 || api.IsInRole(a.Roles)).ToList();
        RefreshCommand = new AsyncCommand(LoadAsync);
        RunActionCommand = new AsyncCommand<GridAction>(RunActionAsync, a => a is not null && (!a.NeedsRow || SelectedRow is not null));
    }

    public ApiService Api => _api;
    public string Title { get; }
    public string Subtitle { get; }
    public IReadOnlyList<GridAction> Actions { get; }
    public bool HasActions => Actions.Count > 0;

    public DataTable? Table { get => GetValue<DataTable?>(); private set => SetValue(value); }
    public DataRowView? SelectedRow { get => GetValue<DataRowView?>(); set => SetValue(value, () => RunActionCommand.RaiseCanExecuteChanged()); }
    public bool IsBusy { get => GetValue<bool>(); set => SetValue(value); }
    public string? Status { get => GetValue<string?>(); set => SetValue(value); }

    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand<GridAction> RunActionCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true; Status = null;
        try
        {
            var json = await _api.GetAsync<JsonElement>(_endpoint());
            Table = JsonTable.From(json);
            Status = $"{Table.Rows.Count:N0} kayıt · {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex) { Status = Ui.Friendly(ex); }
        finally { IsBusy = false; }
    }

    private async Task RunActionAsync(GridAction? action)
    {
        if (action is null) return;
        try
        {
            await action.Run(this, SelectedRow);
            await LoadAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Ui.Error(ex); }
    }

    public int RowId(DataRowView? row) => Convert.ToInt32(JsonTable.Get(row, "id") ?? throw new InvalidOperationException("Önce bir satır seçin."));
}

using AirportManagement.Core.DTOs;
using AirportManagement.Desktop.Services;
using DevExpress.Mvvm;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>
/// Check-in bankosu: PNR + soyad (veya bilet no) ile bilet bulunur, koltuk tercih edilir,
/// gişe check-in'i yapılır (IsOnline = false) ve QR kodlu biniş kartı PDF olarak yazdırılır.
/// </summary>
public class CheckInDeskViewModel : ViewModelBase
{
    private readonly ApiService _api;

    public CheckInDeskViewModel(ApiService api)
    {
        _api = api;
        FindCommand = new AsyncCommand(FindAsync, () => !IsBusy);
        CheckInCommand = new AsyncCommand(CheckInAsync, () => SelectedTicket is not null && !IsBusy);
        PrintCommand = new AsyncCommand(PrintAsync, () => Pass is not null);
    }

    public string? Pnr { get => GetValue<string?>(); set => SetValue(value); }
    public string? LastName { get => GetValue<string?>(); set => SetValue(value); }
    public string? TicketNumber { get => GetValue<string?>(); set => SetValue(value); }
    public string? PreferredSeat { get => GetValue<string?>(); set => SetValue(value); }
    public IReadOnlyList<TicketDto> Tickets { get => GetValue<IReadOnlyList<TicketDto>>() ?? []; private set => SetValue(value); }
    public TicketDto? SelectedTicket { get => GetValue<TicketDto?>(); set => SetValue(value, () => CheckInCommand.RaiseCanExecuteChanged()); }
    public BoardingPassDto? Pass { get => GetValue<BoardingPassDto?>(); private set => SetValue(value, () => PrintCommand.RaiseCanExecuteChanged()); }
    public string? Message { get => GetValue<string?>(); private set => SetValue(value); }
    public bool IsBusy { get => GetValue<bool>(); private set => SetValue(value); }

    public AsyncCommand FindCommand { get; }
    public AsyncCommand CheckInCommand { get; }
    public AsyncCommand PrintCommand { get; }

    private CheckInRequest Request() => new()
    {
        PnrCode = Pnr?.Trim().ToUpperInvariant(), LastName = LastName?.Trim(), TicketNumber = string.IsNullOrWhiteSpace(TicketNumber) ? null : TicketNumber.Trim(),
        IsOnline = false
    };

    private async Task FindAsync()
    {
        if (string.IsNullOrWhiteSpace(TicketNumber) && (string.IsNullOrWhiteSpace(Pnr) || string.IsNullOrWhiteSpace(LastName)))
        { Message = "PNR ve soyad ya da bilet numarası girin."; return; }
        IsBusy = true; Message = null; Pass = null;
        try
        {
            Tickets = await _api.PostAsync<List<TicketDto>>("api/checkin/lookup", Request()) ?? [];
            SelectedTicket = Tickets.FirstOrDefault();
            Message = Tickets.Count == 0 ? "Check-in yapılabilecek bilet bulunamadı (check-in kalkıştan 24 saat önce açılır)." : $"{Tickets.Count} bilet bulundu.";
        }
        catch (Exception ex) { Message = Ui.Friendly(ex); }
        finally { IsBusy = false; }
    }

    private async Task CheckInAsync()
    {
        if (SelectedTicket is null) return;
        IsBusy = true; Message = null;
        try
        {
            var req = Request();
            req.TicketId = SelectedTicket.Id;
            req.PreferredSeat = string.IsNullOrWhiteSpace(PreferredSeat) ? null : PreferredSeat.Trim().ToUpperInvariant();
            Pass = await _api.PostAsync<BoardingPassDto>("api/checkin", req);
            Message = $"Check-in tamamlandı · Biniş kartı {Pass.BoardingPassNumber}";
        }
        catch (Exception ex) { Message = Ui.Friendly(ex); }
        finally { IsBusy = false; }
    }

    private async Task PrintAsync()
    {
        if (Pass is null) return;
        try
        {
            var file = await _api.GetFileAsync($"api/checkin/boarding-pass/{Uri.EscapeDataString(Pass.BoardingPassNumber)}/pdf");
            Ui.SaveAndOpen(file.Content, file.FileName);
        }
        catch (Exception ex) { Ui.Error(ex); }
    }
}

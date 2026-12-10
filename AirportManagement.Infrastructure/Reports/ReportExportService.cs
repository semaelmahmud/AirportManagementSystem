using System.Data;
using System.Drawing;
using System.Globalization;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using DevExpress.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Microsoft.Extensions.Configuration;
using static AirportManagement.Infrastructure.Reports.ReportKit;

namespace AirportManagement.Infrastructure.Reports;

/// <summary>
/// Yönetim raporlarının PDF ve Excel (xlsx) çıktısı.
/// Rapor verisi IReportService'ten gelir; burada yalnızca "tablo raporu" şablonuna dökülür:
/// Rapor başlığı + özet satırı → sütun başlıkları (her sayfada tekrar) → veri satırları → sayfa numarası.
/// </summary>
public class ReportExportService(IReportService reports, IConfiguration configuration) : IReportExportService
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<(byte[] Content, string ContentType, string FileName)> ExportAsync(string report, string format, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        format = (format ?? "pdf").ToLowerInvariant();
        if (format is not ("pdf" or "xlsx")) throw new BusinessRuleException("Biçim 'pdf' veya 'xlsx' olmalıdır.");

        var (title, summary, columns, rows) = await LoadAsync(report.ToLowerInvariant(), from, to, ct);
        var xr = BuildTable(title, $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}  ·  {summary}", columns, rows);
        var name = $"{report}-{from:yyyyMMdd}-{to:yyyyMMdd}.{format}";
        return format == "pdf"
            ? (ToPdf(xr), "application/pdf", name)
            : (ToXlsx(xr), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    private sealed record Col(string Header, float Width, TextAlignment Align = TextAlignment.MiddleLeft);

    private async Task<(string Title, string Summary, Col[] Columns, List<object?[]> Rows)> LoadAsync(string report, DateOnly from, DateOnly to, CancellationToken ct)
    {
        switch (report)
        {
            case "daily":
            {
                var d = await reports.GetDailyFlightReportAsync(from, ct);
                return ("Günlük Uçuş Raporu",
                    $"Toplam {d.TotalFlights} uçuş · {d.Departed} kalktı · {d.Delayed} gecikmeli · {d.Cancelled} iptal · {d.TotalPassengers} yolcu",
                    [new("Uçuş", 80), new("Rota", 110), new("Kalkış", 110), new("Durum", 90), new("Kapasite", 75, TextAlignment.MiddleRight),
                     new("Yolcu", 70, TextAlignment.MiddleRight), new("Doluluk %", 75, TextAlignment.MiddleRight), new("Gecikme dk", 72, TextAlignment.MiddleRight), new("Kapı", 65)],
                    d.Rows.Select(r => new object?[] { r.FlightNumber, r.Route, r.ScheduledDeparture.ToString("dd.MM.yyyy HH:mm", Tr), r.Status.ToString(),
                        r.Capacity, r.PassengerCount, r.LoadFactor, r.DelayMinutes, r.GateNumber ?? "—" }).ToList());
            }
            case "passengers":
            {
                var rows = await reports.GetPassengerReportAsync(from, to, ct);
                return ("Yolcu Raporu", $"{rows.Count} yolcu · toplam harcama {rows.Sum(r => r.TotalSpent).ToString("N2", Tr)} ₺",
                    [new("No", 50, TextAlignment.MiddleRight), new("Ad soyad", 230), new("Uyruk", 130), new("Rezervasyon", 100, TextAlignment.MiddleRight),
                     new("Bilet", 90, TextAlignment.MiddleRight), new("Harcama (₺)", 147, TextAlignment.MiddleRight)],
                    rows.Select(r => new object?[] { r.PassengerId, r.FullName, r.Nationality, r.ReservationCount, r.TicketCount, r.TotalSpent }).ToList());
            }
            case "revenue":
            {
                var d = await reports.GetRevenueReportAsync(from, to, ct);
                return ("Gelir Raporu", $"Brüt {d.Gross.ToString("N2", Tr)} ₺ · iade {d.Refunds.ToString("N2", Tr)} ₺ · net {d.Net.ToString("N2", Tr)} ₺ · {d.PaymentCount} ödeme",
                    [new("Gün", 360), new("Tutar (₺)", 387, TextAlignment.MiddleRight)],
                    d.ByDay.Select(p => new object?[] { p.Label, p.Value }).ToList());
            }
            case "reservations":
            {
                var d = await reports.GetReservationReportAsync(from, to, ct);
                return ("Rezervasyon Raporu", $"{d.Total} rezervasyon · {d.Confirmed} onaylı · {d.Pending} bekleyen · {d.Cancelled} iptal · {d.TotalAmount.ToString("N2", Tr)} ₺",
                    [new("PNR", 80), new("Uçuş", 80), new("Rota", 110), new("Kalkış", 120), new("Durum", 110), new("Bilet", 60, TextAlignment.MiddleRight), new("Tutar (₺)", 187, TextAlignment.MiddleRight)],
                    d.Items.Select(r => new object?[] { r.PnrCode, r.FlightNumber, r.Route, r.ScheduledDeparture.ToString("dd.MM.yyyy HH:mm", Tr), r.Status.ToString(), r.TicketCount, r.TotalAmount }).ToList());
            }
            case "employees":
            {
                var rows = await reports.GetEmployeeReportAsync(from, to, ct);
                return ("Personel Raporu", $"{rows.Count} personel",
                    [new("Sicil", 80), new("Ad soyad", 170), new("Departman", 140), new("Pozisyon", 150), new("Durum", 80), new("İşe giriş", 70), new("Vardiya", 57, TextAlignment.MiddleRight)],
                    rows.Select(r => new object?[] { r.EmployeeNumber, r.FullName, r.DepartmentName, r.Position, r.Status.ToString(), r.HireDate.ToString("dd.MM.yyyy", Tr), r.ShiftsInPeriod }).ToList());
            }
            case "baggage":
            {
                var d = await reports.GetBaggageReportAsync(from, to, ct);
                return ("Bagaj Raporu", $"{d.Total} bagaj · ortalama {d.AverageWeightKg:N1} kg · toplam {d.TotalWeightKg:N0} kg · kayıp/hasarlı {d.LostOrDamaged.Count}",
                    [new("Takip no", 110), new("Yolcu", 170), new("Uçuş", 80), new("Rota", 100), new("Kg", 60, TextAlignment.MiddleRight), new("Durum", 90), new("Konum", 137)],
                    d.LostOrDamaged.Select(b => new object?[] { b.TrackingNumber, b.PassengerName, b.FlightNumber, b.Route, b.WeightKg, b.Status.ToString(), b.CurrentLocation }).ToList());
            }
            default:
                throw new BusinessRuleException("Bilinmeyen rapor. Geçerli değerler: daily, passengers, revenue, reservations, employees, baggage.");
        }
    }

    private XtraReport BuildTable(string title, string subtitle, Col[] cols, List<object?[]> rows)
    {
        // Veri kaynağı: c0..cN sütunlu DataTable (Excel çıktısında sayılar sayı olarak kalır)
        var table = new DataTable("Rows");
        for (var i = 0; i < cols.Length; i++)
            table.Columns.Add($"c{i}", rows.Select(r => r[i]).FirstOrDefault(v => v is not null)?.GetType() ?? typeof(string));
        foreach (var r in rows) table.Rows.Add(r.Select(v => v ?? DBNull.Value).ToArray());

        var report = NewA4(title, landscape: false);
        report.DataSource = table;
        report.DataMember = "Rows";
        var scale = PageWidth / cols.Sum(c => c.Width);

        var header = new ReportHeaderBand { HeightF = 92 };
        header.Controls.Add(Label("✈  " + (configuration["Airport:Name"] ?? "Airport Management"), 0, 0, 500, 22, 10, true, Violet));
        header.Controls.Add(Label(title, 0, 24, 600, 34, 18, true));
        header.Controls.Add(Label(subtitle, 0, 60, PageWidth, 20, 8.5f, false, Muted));
        report.Bands.Add(header);

        var pageHeader = new PageHeaderBand { HeightF = 28 };
        pageHeader.Controls.Add(Row(cols, scale, i => cols[i].Header, isHeader: true));
        report.Bands.Add(pageHeader);

        var detail = new DetailBand { HeightF = 22 };
        var dataRow = Row(cols, scale, _ => string.Empty, isHeader: false);
        var cells = dataRow.Rows[0].Cells;
        for (var i = 0; i < cols.Length; i++)
        {
            var cell = cells[i];
            var type = table.Columns[i].DataType;
            cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", $"[c{i}]"));
            if (type == typeof(decimal) || type == typeof(double)) cell.TextFormatString = "{0:N2}";
        }
        detail.Controls.Add(dataRow);
        report.StyleSheet.Add(new XRControlStyle { Name = "Even", BackColor = Soft });
        dataRow.EvenStyleName = "Even";
        report.Bands.Add(detail);

        var footer = new PageFooterBand { HeightF = 30 };
        footer.Controls.Add(new XRPageInfo
        {
            BoundsF = new RectangleF(PageWidth - 200, 8, 200, 18), TextFormatString = "Sayfa {0} / {1}",
            PageInfo = PageInfo.NumberOfTotal, TextAlignment = TextAlignment.TopRight,
            Font = new DXFont(FontName, 7.5f), ForeColor = Muted
        });
        footer.Controls.Add(Label($"Oluşturma: {DateTime.Now.ToString("dd.MM.yyyy HH:mm", Tr)}", 0, 8, 300, 18, 7.5f, false, Muted));
        report.Bands.Add(footer);

        if (rows.Count == 0)
        {
            var summary = new ReportFooterBand { HeightF = 40 };
            summary.Controls.Add(Label("Seçilen dönemde kayıt bulunamadı.", 0, 10, PageWidth, 20, 10, false, Muted));
            report.Bands.Add(summary);
        }
        return report;
    }

    private static XRTable Row(Col[] cols, float scale, Func<int, string> text, bool isHeader)
    {
        var t = new XRTable { BoundsF = new RectangleF(0, 0, PageWidth, isHeader ? 28 : 22) };
        t.BeginInit();
        var row = new XRTableRow();
        for (var i = 0; i < cols.Length; i++)
        {
            row.Cells.Add(new XRTableCell
            {
                Text = text(i),
                WidthF = cols[i].Width * scale,
                TextAlignment = cols[i].Align,
                Padding = new PaddingInfo(6, 6, 0, 0),
                Font = new DXFont(FontName, isHeader ? 8f : 8.5f, isHeader ? DXFontStyle.Bold : DXFontStyle.Regular),
                ForeColor = isHeader ? Color.White : Ink,
                BackColor = isHeader ? Night : Color.Transparent,
                Borders = isHeader ? BorderSide.None : BorderSide.Bottom,
                BorderColor = Line
            });
        }
        t.Rows.Add(row);
        t.EndInit();
        return t;
    }
}

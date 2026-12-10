using System.Drawing;
using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.BarCode;
using DevExpress.XtraReports.UI;

namespace AirportManagement.Infrastructure.Reports;

/// <summary>
/// DevExpress Reporting için küçük yardımcılar: marka renkleri, etiket, panel, QR kod.
/// Ölçü birimi: 1/100 inç (A4 genişliği 827; 40'lık kenar boşluklarıyla kullanılabilir alan 747).
/// </summary>
internal static class ReportKit
{
    public const string FontName = "Segoe UI";
    public const float PageWidth = 747f;

    public static readonly Color Ink = Color.FromArgb(11, 10, 18);
    public static readonly Color Night = Color.FromArgb(20, 17, 31);
    public static readonly Color Blue = Color.FromArgb(37, 99, 235);
    public static readonly Color Violet = Color.FromArgb(124, 58, 237);
    public static readonly Color Gold = Color.FromArgb(255, 197, 49);
    public static readonly Color Muted = Color.FromArgb(110, 114, 140);
    public static readonly Color Line = Color.FromArgb(225, 226, 236);
    public static readonly Color Soft = Color.FromArgb(246, 245, 252);

    public static XtraReport NewA4(string title, bool landscape = false) => new()
    {
        DisplayName = title,
        PaperKind = DXPaperKind.A4,
        Landscape = landscape,
        Margins = new DXMargins(40, 40, 40, 40),
        Font = new DXFont(FontName, 9f)
    };

    public static XRLabel Label(string text, float x, float y, float w, float h, float size = 9f, bool bold = false,
        Color? color = null, TextAlignment align = TextAlignment.TopLeft, bool wrap = false) => new()
    {
        Text = text,
        BoundsF = new RectangleF(x, y, w, h),
        Font = new DXFont(FontName, size, bold ? DXFontStyle.Bold : DXFontStyle.Regular),
        ForeColor = color ?? Ink,
        BackColor = Color.Transparent,
        TextAlignment = align,
        Padding = new PaddingInfo(0, 0, 0, 0),
        WordWrap = wrap,
        Multiline = wrap,
        CanGrow = false,
        CanShrink = false
    };

    /// <summary>Küçük başlık + değer çifti (bilet ve biniş kartı alanları).</summary>
    public static void Field(XRControl parent, string caption, string value, float x, float y, float w, float valueSize = 12f, Color? valueColor = null)
    {
        parent.Controls.Add(Label(caption.ToUpperInvariant(), x, y, w, 16, 7f, true, Muted));
        parent.Controls.Add(Label(value, x, y + 16, w, valueSize * 2.2f, valueSize, true, valueColor ?? Ink));
    }

    public static XRPanel Panel(float x, float y, float w, float h, Color back, Color? border = null) => new()
    {
        BoundsF = new RectangleF(x, y, w, h),
        BackColor = back,
        BorderColor = border ?? back,
        Borders = border is null ? BorderSide.None : BorderSide.All,
        BorderWidth = border is null ? 0 : 1
    };

    /// <summary>Gerçek, okutulabilir QR kod (ISO/IEC 18004, hata düzeltme seviyesi M).</summary>
    public static XRBarCode Qr(string data, float x, float y, float size)
    {
        var generator = new QRCodeGenerator
        {
            ErrorCorrectionLevel = QRCodeErrorCorrectionLevel.M,
            CompactionMode = QRCodeCompactionMode.Byte
        };
        return new XRBarCode
        {
            BoundsF = new RectangleF(x, y, size, size),
            Symbology = generator,
            Text = data,
            ShowText = false,
            AutoModule = true,
            Padding = new PaddingInfo(0, 0, 0, 0),
            BackColor = Color.White,
            ForeColor = Ink
        };
    }

    public static byte[] ToPdf(XtraReport report)
    {
        using var ms = new MemoryStream();
        report.ExportToPdf(ms, new PdfExportOptions { DocumentOptions = { Author = "Airport Management System", Title = report.DisplayName } });
        return ms.ToArray();
    }

    public static byte[] ToXlsx(XtraReport report)
    {
        using var ms = new MemoryStream();
        report.ExportToXlsx(ms, new XlsxExportOptions { SheetName = report.DisplayName.Length > 31 ? report.DisplayName[..31] : report.DisplayName });
        return ms.ToArray();
    }
}

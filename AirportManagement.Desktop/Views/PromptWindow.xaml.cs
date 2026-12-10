using System.Windows;
using DevExpress.Xpf.Core;

namespace AirportManagement.Desktop.Views;

/// <summary>Seçim + en fazla iki metin alanı soran küçük diyalog (durum değiştirme, yanıt yazma vb.).</summary>
public partial class PromptWindow : ThemedWindow
{
    public PromptWindow() => InitializeComponent();

    public record Result(string? Choice, string Text1, string Text2);

    /// <summary>Diyaloğu gösterir. Vazgeçilirse null döner. choices null ise seçim alanı gizlenir.</summary>
    public static Result? Ask(string title, string info, IEnumerable<string>? choices = null, string? choiceLabel = null, string? defaultChoice = null,
        string? text1Label = null, string? text1 = null, string? text2Label = null, string? text2 = null)
    {
        var w = new PromptWindow { Title = title, Owner = System.Windows.Application.Current.MainWindow };
        w.Heading.Text = title; w.Info.Text = info;
        if (choices is null) { w.Choice.Visibility = w.ChoiceLabel.Visibility = Visibility.Collapsed; }
        else
        {
            w.ChoiceLabel.Text = choiceLabel ?? "Seçim";
            w.Choice.ItemsSource = choices.ToList();
            w.Choice.EditValue = defaultChoice ?? choices.FirstOrDefault();
        }
        if (text1Label is null) w.Text1.Visibility = w.Text1Label.Visibility = Visibility.Collapsed; else { w.Text1Label.Text = text1Label; w.Text1.Text = text1 ?? ""; }
        if (text2Label is null) w.Text2.Visibility = w.Text2Label.Visibility = Visibility.Collapsed; else { w.Text2Label.Text = text2Label; w.Text2.Text = text2 ?? ""; }
        return w.ShowDialog() == true ? new Result(w.Choice.EditValue as string, w.Text1.Text?.Trim() ?? "", w.Text2.Text?.Trim() ?? "") : null;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}

using System.Text;

namespace DroneMissionManager.Forms;

public sealed record RecordDetail(
    string Title, string Subtitle, string Status, IReadOnlyList<(string Label, string Value)> Fields)
{
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public double? Battery { get; init; }
}

// Seçili kaydın ayrıntıları; seçim yoksa ne yapılacağını anlatır.
internal sealed class DetailPanel : CardPanel
{
    private readonly HtmlView view = new();
    private readonly TableLayoutPanel buttons = new()
    {
        Dock = DockStyle.Bottom, Height = 46, ColumnCount = 2, BackColor = UiTheme.SurfaceDark
    };
    private readonly string emptyHint;

    public DetailPanel(string emptyHint) : base("Ayrıntılar")
    {
        this.emptyHint = emptyHint;
        Dock = DockStyle.Right;
        Width = 330;
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Controls.Add(view);
        Controls.Add(buttons);
        view.BringToFront();
        Show(null);
    }

    // Döndürülen eylem düğmenin etkinliğini yeniler.
    public Action AddButton(PageCommand command, string role)
    {
        var button = UiKit.CreateButton(command.Caption, command.Execute, role);
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(3, 8, 3, 0);
        buttons.Controls.Add(button);
        return () => button.Enabled = command.CanExecute();
    }

    public void Show(RecordDetail? detail) => view.Show(() => detail == null ? BuildEmpty() : Build(detail));

    private string BuildEmpty() =>
        "<div class='page'><div class='title'>Kayıt seçilmedi</div>" +
        $"<div class='muted' style='margin-top: 8px;'>{Html.Text(emptyHint)}</div></div>";

    private static string Build(RecordDetail detail)
    {
        StringBuilder html = new("<div class='page'>");
        html.Append($"<div class='big'>{Html.Text(detail.Title)}</div>");
        html.Append($"<div class='muted' style='margin-bottom: 10px;'>{Html.Text(detail.Subtitle)}</div>");
        if (detail.Status.Length > 0)
            html.Append($"<div class='row'>{Html.Badge(detail.Status, StatusStyle.KindOf(detail.Status))}</div>");

        if (detail.Battery is double battery)
            html.Append("<div class='row between' style='margin-top: 14px;'>" +
                        $"<div class='label'>Kayıtlı batarya</div><div>%{battery:0}</div></div>" +
                        "<div class='track' style='margin-top: 6px;'>" +
                        $"<div class='bar bar{StatusStyle.BatteryKind(battery)}' style='width: {(int)battery}%;'></div></div>");

        foreach (string warning in detail.Warnings)
            html.Append("<div class='Warning' style='border-radius: 8px; padding: 8px 10px; margin-top: 10px;'>" +
                        $"▲ {Html.Text(warning)}</div>");

        html.Append("<div style='margin-top: 12px;'>");
        foreach (var (label, value) in detail.Fields)
            html.Append(Html.Field(label, value.Length == 0 ? "-" : value));
        return html.Append("</div></div>").ToString();
    }
}

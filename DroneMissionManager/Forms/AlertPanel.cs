using DevExpress.XtraEditors;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Forms;

// Sağdan açılan bildirim listesi. Karta tıklanınca ilgili kayıt açılır.
internal sealed class AlertPanel : CardPanel
{
    private const string Prefix = "alert";
    private const int Limit = 30;

    private const string Styles = """
        .alert { display: flex; flex-direction: column; padding: 10px 12px; margin-bottom: 8px; border-radius: 10px; background-color: %raised%; border: 1px solid %border%; cursor: pointer; }
        .alert:hover { border: 1px solid %info%; }
        """;

    private readonly HtmlView view = new();
    private IReadOnlyList<OperationalAlert> alerts = Array.Empty<OperationalAlert>();

    public AlertPanel(Action<string, int?> navigate) : base("Bildirimler")
    {
        Dock = DockStyle.None;       // yerini ana pencere belirler
        Width = 350;
        Note = "Sorun çözülünce kalkar";
        Controls.Add(view);
        view.ElementMouseClick += (sender, e) =>
        {
            // Tıklanan yazı kartın içindeki bir öğe olabilir; karta kadar yukarı çıkılır.
            for (var node = e.Element; node != null; node = node.ParentElement)
            {
                if (node.Id?.StartsWith(Prefix) == true &&
                    int.TryParse(node.Id[Prefix.Length..], out int index) && index < alerts.Count)
                {
                    navigate(alerts[index].Page, alerts[index].RecordId);
                    return;
                }
            }
        };
        ShowAlerts(alerts);
    }

    public void ShowAlerts(IReadOnlyList<OperationalAlert> items)
    {
        alerts = items;
        view.Show(() => "<div class='page'>" +
            (alerts.Count == 0
                ? "<div class='title'>Her şey yolunda</div><div class='muted' style='margin-top: 6px;'>Dikkat gerektiren kayıt yok.</div>"
                : string.Concat(alerts.Take(Limit).Select(BuildCard))) +
            (alerts.Count > Limit ? $"<div class='muted'>ve {alerts.Count - Limit} bildirim daha</div>" : "") +
            "</div>", Styles);
    }

    public void ShowUnavailable(string message) => view.Show(() =>
        "<div class='page'><div class='title'>Bildirimler okunamadı</div>" +
        $"<div class='muted' style='margin-top: 6px;'>{Html.Text(message)}</div></div>");

    private static string BuildCard(OperationalAlert alert, int index)
    {
        StatusKind kind = alert.Level switch
        {
            AlertLevel.Critical => StatusKind.Critical,
            AlertLevel.Warning => StatusKind.Warning,
            _ => StatusKind.Info
        };
        string level = kind == StatusKind.Critical ? "Kritik" : kind == StatusKind.Warning ? "Uyarı" : "Bilgi";
        return $"<div class='alert' id='{Prefix}{index}'>" +
               $"<div class='row between'>{Html.Badge(level, kind)}<div class='muted'>{Html.Text(alert.Page)}</div></div>" +
               $"<div style='margin-top: 8px;'><b>{Html.Text(alert.Title)}</b></div>" +
               $"<div class='muted' style='margin-top: 2px;'>{Html.Text(alert.Detail)}</div></div>";
    }
}

// Veritabanı bağlantısı koptuğunda görünür; bağlantı düzelene kadar kapanmaz.
internal sealed class ConnectionBar : Panel, IThemeAware
{
    private readonly LabelControl text = new() { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
    private readonly SimpleButton retry;

    public ConnectionBar(Action onRetry)
    {
        Dock = DockStyle.Top;
        Height = 48;
        Padding = new Padding(16, 7, 16, 7);
        retry = UiKit.CreateButton("Yeniden Dene", onRetry, "danger");
        retry.Dock = DockStyle.Right;
        Controls.Add(text);
        Controls.Add(retry);
        ApplyTheme(UiTheme.IsDark);
    }

    public void Update(HealthResult database)
    {
        text.Text = $"✕  Veritabanı bağlantısı yok. {database.Message}";
        Visible = !database.IsHealthy;
    }

    public void ApplyTheme(bool dark)
    {
        BackColor = UiTheme.Red100;
        UiTheme.ConfigureLabel(text, 9.75F, FontStyle.Bold, UiTheme.Red600);
        text.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        text.Appearance.Options.UseTextOptions = true;
        UiTheme.ConfigureButton(retry, "danger");
    }
}

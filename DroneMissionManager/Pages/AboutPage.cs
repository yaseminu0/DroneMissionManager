using System.Diagnostics;
using System.Text;
using DroneMissionManager.Forms;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Pages
{
    // Ürün kartı: amblem, kapsam, kullanılan teknolojiler ve isteğe bağlı sistem denetimi.
    public sealed class AboutPage : PageBase, IThemeAware, ICommandPage
    {
        private const string Styles = """
            .hero { display: flex; flex-direction: row; align-items: center; padding: 24px 28px; border-radius: 14px; background-color: %raised%; border: 1px solid %border%; }
            .product { font-weight: bold; font-size: 26px; color: %text%; }
            .tagline { font-size: 14px; color: %info%; margin-top: 4px; }
            .badges { display: flex; flex-direction: row; flex-wrap: wrap; margin-top: 14px; }
            .tech { padding: 5px 12px; margin: 0px 8px 8px 0px; border-radius: 13px; border: 1px solid %border%; background-color: %card%; font-size: 12px; font-weight: bold; color: %text%; }
            .columns { display: flex; flex-direction: row; margin-top: 14px; }
            .box { flex-grow: 1; flex-basis: 0px; padding: 16px 20px; margin-right: 14px; border-radius: 12px; background-color: %raised%; border: 1px solid %border%; display: flex; flex-direction: column; }
            .last { margin-right: 0px; }
            """;

        private static readonly string[] Technologies =
            { "C# 13", ".NET 10", "Windows Forms", "DevExpress 26.1", "PostgreSQL 16", "EF Core 10", "Npgsql", "Ollama · Qwen 2.5 3B", "OpenStreetMap", "Natural Earth" };

        private readonly HtmlView view;
        private readonly DevExpress.Utils.SvgImageCollection images = new();
        private List<(HealthResult Result, long Milliseconds)>? checks;
        private bool busy;

        public AboutPage()
        {
            Padding = new Padding(16, 10, 16, 12);
            images.Add("drone", AppIcons.Get(AppIcons.DroneImage));
            view = new HtmlView { HtmlImages = images };
            view.Show(Build, Styles);
            Controls.Add(new CardPanel("", view));
            Disposed += (sender, e) => images.Dispose();
            // Sayfa ilk açıldığında bileşenler bir kez gerçekten denetlenir; kart boş kalmaz.
            HandleCreated += async (sender, e) => { if (checks == null && !busy) await CheckAsync(); };

            Commands = new List<PageCommand>
            {
                new("Sistem", "Sistem Denetimi", AppIcons.Shield, async () => await CheckAsync())
                    { Hint = "Veritabanı, Ollama hizmeti ve modeli şimdi denetler.", CanExecute = () => !busy }
            };
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        void IThemeAware.ApplyTheme(bool dark) => BackColor = UiTheme.Workspace;

        private async Task CheckAsync()
        {
            busy = true;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            IHealthCheck[] list = { new DatabaseHealthCheck(), new OllamaServiceCheck(), new OllamaModelCheck() };
            var results = await Task.WhenAll(list.Select(async check =>
            {
                Stopwatch watch = Stopwatch.StartNew();
                HealthResult result = await check.CheckAsync(timeout.Token);
                return (result, watch.ElapsedMilliseconds);
            }));
            if (IsDisposed)
                return;
            checks = results.ToList();
            busy = false;
            view.Show(Build, Styles);
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private string Build()
        {
            StringBuilder html = new("<div class='page'><div class='hero'><img src='drone' width='220' height='124'>");
            html.Append("<div style='margin-left: 28px; display: flex; flex-direction: column;'>")
                .Append("<div class='product'>DroneMissionManager</div>")
                .Append("<div class='tagline'>İHA Filo ve Görev Yönetimi · Komuta Merkezi</div>")
                .Append($"<div class='muted' style='margin-top: 8px;'>Sürüm {Html.Text(Application.ProductVersion.Split('+')[0])} · Nesne Tabanlı Programlama dönem projesi · Elazığ</div>")
                .Append("<div class='badges'>");
            foreach (string tech in Technologies)
                html.Append($"<div class='tech'>{Html.Text(tech)}</div>");
            html.Append("</div></div></div><div class='columns'>");

            html.Append("<div class='box'><div class='title' style='margin-bottom: 8px;'>Kapsam</div>")
                .Append(Html.Field("Yönetir", "İHA, görev, uçuş, günlük ve kullanıcı kayıtları"))
                .Append(Html.Field("Denetler", "Aynı İHA'ya çakışan görev verilmez"))
                .Append(Html.Field("Raporlar", "PDF, Excel ve CSV çıktısı"))
                .Append(Html.Field("Yapmaz", "Gerçek hava aracı kontrolü, canlı GPS, hava durumu"))
                .Append("</div>");

            html.Append("<div class='box last'><div class='title' style='margin-bottom: 8px;'>Sistem Denetimi</div>");
            if (checks == null)
                html.Append("<div class='muted'>Bileşenleri şimdi denetlemek için üstteki “Sistem Denetimi” komutunu kullanın.</div>");
            else
                foreach (var (result, ms) in checks)
                    html.Append($"<div class='field'><div class='label'>{Html.Text(result.Component)}</div>")
                        .Append(Html.Badge(result.IsHealthy ? $"Çalışıyor · {ms} ms" : "Sorun var",
                            result.IsHealthy ? StatusKind.Good : StatusKind.Critical))
                        .Append("</div>");
            html.Append("</div></div></div>");
            return html.ToString();
        }
    }
}

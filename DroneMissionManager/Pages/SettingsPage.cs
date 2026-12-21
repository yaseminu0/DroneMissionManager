using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Pages
{
    // Tema seçimi, sistem bileşenlerinin durumu ve bağlantı bilgisi.
    public sealed class SettingsPage : XtraUserControl, ICommandPage, IThemeAware
    {
        private readonly List<IHealthCheck> checks = new()
        {
            new DatabaseHealthCheck(),
            new OllamaServiceCheck(),
            new OllamaModelCheck()
        };

        private readonly GridControl grid;
        private readonly SimpleButton darkButton;
        private readonly SimpleButton lightButton;
        private readonly TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        private bool busy;

        public SettingsPage(Action<bool> setTheme)
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(11, 5, 11, 7);

            Commands = new List<PageCommand>
            {
                new("Sistem", "Durumu Yenile", AppIcons.Refresh, async () => await RefreshStatusAsync())
                {
                    Hint = "Veritabanı ve yapay zekâ bileşenlerini yeniden denetler.",
                    CanExecute = () => !busy
                }
            };

            darkButton = UiKit.CreateButton("Koyu Tema", () => setTheme(true));
            lightButton = UiKit.CreateButton("Açık Tema", () => setTheme(false));

            (grid, var view) = UiKit.CreateGrid(new[]
            {
                new ColumnSpec(nameof(HealthResult.Component), "Bileşen"),
                new ColumnSpec(nameof(HealthResult.Status), "Durum"),
                new ColumnSpec(nameof(HealthResult.Message), "Açıklama")
            }, searchable: false);
            view.RowHeight = 46;
            view.Columns[nameof(HealthResult.Status)].Width = 60;

            HtmlView database = new();
            database.Show(() => "<div class='page'><div>" +
                Html.Field("Veritabanı", "PostgreSQL") +
                Html.Field("Bağlantı kaynağı", "DRONE_DB_CONNECTION ortam değişkeni") +
                Html.Field("Parola", "Uygulama dosyalarında saklanmaz") + "</div></div>");

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, UiKit.Scale(184)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(CreateThemeCard(), 0, 0);
            layout.Controls.Add(new CardPanel("Bağlantı Bilgisi", database) { Margin = new Padding(5) }, 1, 0);
            CardPanel status = new("Sistem Durumu", grid) { Margin = new Padding(5) };
            layout.Controls.Add(status, 0, 1);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);

            ApplyTheme(UiTheme.IsDark);
            Load += async (sender, e) => await RefreshStatusAsync();
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        void IThemeAware.ApplyTheme(bool dark) => ApplyTheme(dark);

        private void ApplyTheme(bool dark)
        {
            BackColor = layout.BackColor = UiTheme.Workspace;
            UiTheme.ConfigureButton(darkButton, dark ? "primary" : "secondary");
            UiTheme.ConfigureButton(lightButton, dark ? "secondary" : "primary");
        }

        private CardPanel CreateThemeCard()
        {
            TableLayoutPanel buttons = new() { ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foreach (SimpleButton button in new[] { darkButton, lightButton })
            {
                button.Dock = DockStyle.Top;
                button.Height = 56;
                button.Margin = new Padding(3, 12, 3, 0);
                buttons.Controls.Add(button);
            }
            return new CardPanel("Görünüm", buttons) { Margin = new Padding(5), Note = "Bu bilgisayarda hatırlanır" };
        }

        private async Task RefreshStatusAsync()
        {
            SetBusy(true);
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            HealthResult[] results = await Task.WhenAll(
                checks.Select(check => check.CheckAsync(timeout.Token)));

            // Kullanıcı beklerken başka sayfaya geçmiş olabilir.
            if (IsDisposed)
                return;

            grid.DataSource = results.ToList();
            SetBusy(false);
        }

        private void SetBusy(bool value)
        {
            busy = value;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

using System.Diagnostics;
using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Pages
{
    // Uygulamanın kendi durumu: bağlantılar, oturum, başarım ve işlem geçmişi.
    // Yalnızca gerçekten ölçülen değerler gösterilir.
    public sealed class MonitorPage : XtraUserControl, ICommandPage, IThemeAware
    {
        // Bu sürümde gerçekten bağlı olmayan özellikler; ekranda "var" gibi gösterilmez.
        private static readonly (string Name, string Reason)[] Unavailable =
        {
            ("Canlı telemetri ve GPS", "İHA bağlantısı yok; haritadaki rotalar plandır"),
            ("Hava durumu", "Hava durumu hizmetine bağlı değil"),
            ("Eşitleme", "Tek veritabanı kullanılır, eşitleme yok"),
            ("Yedekleme", "PostgreSQL araçlarıyla (pg_dump) yapılmalıdır")
        };

        private readonly KpiStrip metrics = new(_ => { }) { Dock = DockStyle.Fill, Margin = new Padding(5, 0, 5, 4) };
        private long? databaseMs, modelMs;
        private string databaseStatus = "denetleniyor", modelStatus = "denetleniyor";

        private readonly HtmlView connections = new();
        private readonly HtmlView session = new();
        private readonly HtmlView missing = new();
        private readonly DevExpress.XtraGrid.GridControl journal;
        private readonly System.Windows.Forms.Timer clock = new() { Interval = 2000 };
        private bool checking;

        public MonitorPage()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(11, 5, 11, 7);
            BackColor = UiTheme.Workspace;

            Commands = new List<PageCommand>
            {
                new("Sistem", "Yeniden Denetle", AppIcons.Refresh, async () => await CheckAsync())
                    { Hint = "Bağlantıları ve sorgu süresini yeniden ölçer.", CanExecute = () => !checking }
            };

            (journal, var view) = UiKit.CreateGrid(new[]
            {
                new ColumnSpec(nameof(JournalEntry.Time), "Zaman", true),
                new ColumnSpec(nameof(JournalEntry.Type), "Tür"),
                new ColumnSpec(nameof(JournalEntry.Message), "Mesaj")
            }, searchable: false);
            view.Columns[nameof(JournalEntry.Time)].DisplayFormat.FormatString = "HH:mm:ss";
            view.Columns[nameof(JournalEntry.Time)].MaxWidth = 140;
            view.Columns[nameof(JournalEntry.Type)].MaxWidth = 110;
            UiTheme.SetEmptyDetail(view, "Bu oturumda hata veya uyarı kaydedilmedi.");

            // Üstte ölçüm kartları; altında bağlantılar, oturum, kayıtlar ve özellik durumu.
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = UiTheme.Workspace };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, UiKit.Scale(118)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            layout.Controls.Add(metrics, 0, 0);
            layout.SetColumnSpan(metrics, 2);
            layout.Controls.Add(Card("Bağlantılar", connections, "Sayfa açılınca ölçülür"), 0, 1);
            layout.Controls.Add(Card("Oturum ve Başarım", session, "2 saniyede bir yenilenir"), 1, 1);
            layout.Controls.Add(Card("Oturum Kayıtları", journal, "Uygulama kapanınca silinir"), 0, 2);
            layout.Controls.Add(Card("Özellik Durumu", missing, "Etkin ve bağlı olmayanlar"), 1, 2);
            Controls.Add(layout);
            ShowFeatures(null);
            ShowMetrics();

            clock.Tick += (sender, e) => { ShowSession(); ShowMetrics(); };
            SessionJournal.Changed += OnJournalChanged;
            Load += async (sender, e) =>
            {
                ShowJournal();
                ShowSession();
                clock.Start();
                await CheckAsync();
            };
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        void IThemeAware.ApplyTheme(bool dark)
        {
            BackColor = UiTheme.Workspace;
            ShowMetrics();
        }

        private static CardPanel Card(string title, Control body, string note) =>
            new(title, body) { Margin = new Padding(5), Note = note };

        private async Task CheckAsync()
        {
            checking = true;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
            connections.Show(() => "<div class='page'><div class='muted'>Denetleniyor...</div></div>");

            IHealthCheck[] checks = { new DatabaseHealthCheck(), new OllamaServiceCheck(), new OllamaModelCheck() };
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            var results = await Task.WhenAll(checks.Select(async check =>
            {
                Stopwatch watch = Stopwatch.StartNew();
                HealthResult result = await check.CheckAsync(timeout.Token);
                return (Result: result, Milliseconds: watch.ElapsedMilliseconds);
            }));

            // İstisnalar arka plan görevinin içinde yakalanır.
            Stopwatch read = Stopwatch.StartNew();
            (DataSnapshot? data, (int Total, int Active)? users, string? failure) = await Task.Run<(DataSnapshot?, (int, int)?, string?)>(() =>
            {
                try
                {
                    using Data.AppDbContext db = new();
                    return (new SnapshotService().Load(), (db.Users.Count(), db.Users.Count(u => u.IsActive)), null);
                }
                catch (Exception exception)
                {
                    return (null, null, ErrorMessages.From(exception));
                }
            });
            string query = data == null ? failure ?? "okunamadı"
                : $"{data.Drones.Count + data.Missions.Count + data.Flights.Count + data.Logs.Count} kayıt {read.ElapsedMilliseconds} ms içinde okundu";

            if (IsDisposed)
                return;

            databaseMs = results[0].Result.IsHealthy ? Math.Max(1, results[0].Milliseconds) : null;
            modelMs = results[2].Result.IsHealthy ? Math.Max(1, results[2].Milliseconds) : null;
            databaseStatus = results[0].Result.Status;
            modelStatus = results[2].Result.Status;
            ShowFeatures(users);
            ShowMetrics();

            connections.Show(() => "<div class='page'><div>" + string.Concat(results.Select(item =>
                "<div class='field'><div>" +
                $"<div>{Html.Text(item.Result.Component)}</div><div class='muted'>{Html.Text(item.Result.Message)}</div></div>" +
                "<div class='row'>" +
                $"<div class='muted' style='margin-right: 10px;'>{Math.Max(1, item.Milliseconds)} ms</div>" +
                Html.Badge(item.Result.Status, item.Result.IsHealthy ? StatusKind.Good : StatusKind.Critical) +
                "</div></div>")) + Html.Field("Tüm kayıtlar", query) + "</div></div>");
            checking = false;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }

        // Özellik durumu: etkin olanlar gerçek değerleriyle, bağlı olmayanlar nedeniyle yazılır.
        private void ShowFeatures((int Total, int Active)? users)
        {
            SmtpSettings? smtp = SmtpSettings.FromEnvironment();
            (string Name, string Detail, bool On)[] active =
            {
                ("Kullanıcı hesapları ve roller", users is { } u ? $"{u.Total} hesap · {u.Active} etkin · Yönetici / Operatör / Teknisyen" : "veritabanından okunuyor...", true),
                ("E-postayla parola sıfırlama", smtp == null ? "SMTP tanımlı değil (DRONE_SMTP_HOST)" : $"SMTP: {smtp.Endpoint}", smtp != null),
                ("Elazığ haritası", $"OpenStreetMap · {ProvinceCatalog.Region.Places.Count} mahalle ve önemli yer", true),
                ("Görev çakışma denetimi", "Aynı İHA'ya saatleri çakışan açık görev engellenir", true)
            };
            missing.Show(() => "<div class='page'><div>" +
                string.Concat(active.Select(item =>
                    $"<div class='field'><div><div>{Html.Text(item.Name)}</div><div class='muted'>{Html.Text(item.Detail)}</div></div>" +
                    Html.Badge(item.On ? "Etkin" : "Kapalı", item.On ? StatusKind.Good : StatusKind.Warning) + "</div>")) +
                string.Concat(Unavailable.Select(item =>
                    $"<div class='field'><div><div>{Html.Text(item.Name)}</div><div class='muted'>{Html.Text(item.Reason)}</div></div>" +
                    Html.Badge("Bağlı değil", StatusKind.Neutral) + "</div>")) + "</div></div>");
        }

        private void ShowMetrics()
        {
            using Process process = Process.GetCurrentProcess();
            TimeSpan open = DateTime.Now - SessionJournal.StartedAt;
            int errors = SessionJournal.Entries.Count(entry => entry.Type == "Hata");
            metrics.SetTiles(new[]
            {
                new DashboardTile("PostgreSQL", databaseMs is long db ? $"{db} ms" : "—", $"Bağlantı · {databaseStatus}", AppIcons.Database, "")
                    { Accent = databaseMs != null ? UiTheme.Green600 : UiTheme.Red600 },
                new DashboardTile("Yapay Zekâ", modelMs is long ai ? $"{ai} ms" : "—", $"Ollama · {modelStatus}", AppIcons.Assistant, "")
                    { Accent = modelMs != null ? UiTheme.Cyan : UiTheme.Amber600 },
                new DashboardTile("Açık Kalma", $"{(int)open.TotalHours} sa {open.Minutes} dk", $"Başlangıç {SessionJournal.StartedAt:HH:mm}", AppIcons.Duration, "")
                    { Accent = UiTheme.Blue600 },
                new DashboardTile("Bellek", $"{process.WorkingSet64 / 1024 / 1024} MB", $"İşlemci {process.TotalProcessorTime.TotalSeconds:0} sn", AppIcons.Gauge, "")
                    { Accent = UiTheme.Violet600 },
                new DashboardTile("Oturum Hataları", $"{errors}", errors == 0 ? "Hata kaydı yok" : "Oturum kayıtlarına bakın", AppIcons.Monitor, "")
                    { Accent = errors == 0 ? UiTheme.Green600 : UiTheme.Red600 }
            });
            metrics.Arrange(metrics.Width);
        }

        private void ShowSession()
        {
            using Process process = Process.GetCurrentProcess();
            TimeSpan open = DateTime.Now - SessionJournal.StartedAt;
            int errors = SessionJournal.Entries.Count(entry => entry.Type == "Hata");
            session.Show(() => "<div class='page'><div>" +
                Html.Field("Başlangıç", $"{SessionJournal.StartedAt:dd.MM.yyyy HH:mm}") +
                Html.Field("Açık kalma", $"{(int)open.TotalHours} sa {open.Minutes} dk {open.Seconds} sn") +
                Html.Field("Bellek", $"{process.WorkingSet64 / 1024 / 1024} MB") +
                Html.Field("İşlemci süresi", $"{process.TotalProcessorTime.TotalSeconds:0.0} sn") +
                Html.Field("Hata sayısı", $"{errors}") + "</div></div>");
        }

        // Günlük arka plan görevlerinden de güncellenebilir; tablo yalnızca arayüz iş parçacığında yenilenir.
        private void OnJournalChanged(object? sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            if (InvokeRequired)
                BeginInvoke(ShowJournal);
            else
                ShowJournal();
        }

        private void ShowJournal() => journal.DataSource = SessionJournal.Entries.ToList();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SessionJournal.Changed -= OnJournalChanged;
                clock.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

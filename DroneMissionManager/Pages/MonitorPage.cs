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
        private static readonly (string Name, string Reason)[] Unavailable =
        {
            ("Canlı telemetri ve GPS", "İHA bağlantısı bu sürümde yok"),
            ("Hava durumu", "Hava durumu hizmetine bağlı değil"),
            ("Kullanıcı hesapları", "Veritabanında kullanıcı tablosu yok"),
            ("Eşitleme", "Tek veritabanı kullanılır, eşitleme yok"),
            ("Yedekleme", "PostgreSQL araçlarıyla yapılmalıdır")
        };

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

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = UiTheme.Workspace };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.Controls.Add(Card("Bağlantılar", connections, ""), 0, 0);
            layout.Controls.Add(Card("Oturum ve Başarım", session, "2 saniyede bir yenilenir"), 1, 0);
            layout.Controls.Add(Card("Oturum Kayıtları", journal, "Uygulama kapanınca silinir"), 0, 1);
            layout.Controls.Add(Card("Bağlı Olmayan Özellikler", missing, "Bu sürümde yok"), 1, 1);
            Controls.Add(layout);

            missing.Show(() => "<div class='page'><div>" + string.Concat(Unavailable.Select(item =>
                $"<div class='field'><div>{Html.Text(item.Name)}</div><div class='muted'>{Html.Text(item.Reason)}</div></div>")) + "</div></div>");

            clock.Tick += (sender, e) => ShowSession();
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

        void IThemeAware.ApplyTheme(bool dark) => BackColor = UiTheme.Workspace;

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

            string query;
            try
            {
                Stopwatch watch = Stopwatch.StartNew();
                DataSnapshot data = await Task.Run(() => new SnapshotService().Load());
                int count = data.Drones.Count + data.Missions.Count + data.Flights.Count + data.Logs.Count;
                query = $"{count} kayıt {watch.ElapsedMilliseconds} ms içinde okundu";
            }
            catch (Exception exception)
            {
                query = ErrorMessages.From(exception);
            }

            if (IsDisposed)
                return;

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

        private void OnJournalChanged(object? sender, EventArgs e) => ShowJournal();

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

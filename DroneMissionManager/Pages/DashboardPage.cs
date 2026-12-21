using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages
{
    // Tüm rakamlar, grafikler ve harita PostgreSQL kayıtlarından hesaplanır.
    public sealed class DashboardPage : XtraUserControl, ICommandPage, IThemeAware
    {
        private const string DronesPage = "İHA Yönetimi";
        private const string MissionsPage = "Görev Yönetimi";
        private const string FlightsPage = "Uçuş Kayıtları";
        private const string LogsPage = "Uçuş Günlükleri";
        private const string MaintenancePage = "Bakım Panosu";
        private const string AssistantPage = "Yapay Zekâ Asistanı";
        private const string ReportsPage = "Raporlar";
        private const int TrendWeeks = 10;
        private const int SideMargin = 14;
        private const int TopMargin = 8;
        private const int MinimumContentHeight = 510;   // küçük pencerede sayfa kaydırılır

        private readonly XtraScrollableControl scroller = new() { Dock = DockStyle.Fill };
        private readonly TableLayoutPanel layout = new() { ColumnCount = 2, RowCount = 3 };
        private readonly KpiStrip tiles;
        private readonly MissionMap map = new();
        private readonly HtmlView mapInfo = new() { Dock = DockStyle.Bottom, Height = UiKit.Scale(50) };
        private readonly SkeletonPanel skeleton = new() { Dock = DockStyle.Fill };
        private readonly CardPanel missionStatus = new("Görev Durumları") { Note = "Kayıt sayısı" };
        private readonly CardPanel droneStatus = new("Filo Durumu");
        private readonly CardPanel recentMissions = new("Son Görevler");
        private readonly CardPanel recentFlights = new("Son Uçuşlar");
        private readonly CardPanel recentLogs = new("Son Günlük Olayları");
        private readonly Action<string, int>? navigateToRecord;
        private DataSnapshot? data;

        public DashboardPage(Action<string> navigate, Action<string, int>? openRecord = null, Action<string>? createRecord = null)
        {
            navigateToRecord = openRecord;
            Dock = DockStyle.Fill;

            // Hızlı eylemler: yetkisi olmayan kullanıcıya kayıt ekleme düğmesi gösterilmez.
            List<PageCommand> commands = new();
            if (createRecord != null && Security.UserSession.CanEdit(Security.AppArea.Missions))
                commands.Add(new("Hızlı İşlem", "Yeni Görev", AppIcons.Add, () => createRecord("Görev Yönetimi"))
                    { Hint = "Görev Yönetimi sayfasını boş görev formuyla açar." });
            if (createRecord != null && Security.UserSession.CanEdit(Security.AppArea.Drones))
                commands.Add(new("Hızlı İşlem", "Yeni İHA", AppIcons.DroneLine, () => createRecord("İHA Yönetimi"))
                    { Hint = "İHA Yönetimi sayfasını boş İHA formuyla açar." });
            commands.Add(new("Hızlı İşlem", "Asistana Sor", AppIcons.Assistant, () => navigate(AssistantPage))
                { Hint = "Yapay zekâ asistanını açar; sayım soruları veritabanından yanıtlanır." });
            commands.Add(new("Veri", "Yenile", AppIcons.Refresh, async () => await LoadDataAsync())
                { Hint = "Göstergeleri veritabanından yeniden hesaplar." });
            commands.Add(new("Veri", "Raporlar", AppIcons.Report, () => navigate(ReportsPage))
                { Hint = "PDF, Excel ve CSV raporlarını hazırlar." });
            Commands = commands;

            // Üstte göstergeler; ortada Elazığ haritası ve durum grafikleri; altta son kayıtlar.
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

            tiles = new KpiStrip(navigate) { Dock = DockStyle.Fill, Margin = new Padding(5, 0, 5, 4) };
            layout.Controls.Add(tiles, 0, 0);
            layout.SetColumnSpan(tiles, 2);

            CardPanel mapCard = new("Operasyon Haritası · Elazığ", map) { Note = MissionMap.Explanation };
            mapCard.Controls.Add(mapInfo);
            Place(mapCard, 0, 1);
            Place(Stack(missionStatus, droneStatus), 1, 1);
            TableLayoutPanel recent = Columns(recentMissions, recentFlights, recentLogs);
            Place(recent, 0, 2);
            layout.SetColumnSpan(recent, 2);

            scroller.Controls.Add(layout);
            Controls.Add(scroller);
            Controls.Add(skeleton);
            skeleton.BringToFront();
            ShowMapInfo(null, null);

            map.ProvinceClicked += (province, group) =>
            {
                map.Highlight(province);
                ShowMapInfo(province, group);
            };
            ApplyColors();
            scroller.Resize += (sender, e) => ArrangeLayout();
            Load += async (sender, e) => await LoadDataAsync();
        }

        public IReadOnlyList<PageCommand> Commands { get; }

        // Panel komutları her zaman etkindir; olay yalnızca arayüz sözleşmesi içindir.
        event EventHandler? ICommandPage.CommandStateChanged { add { } remove { } }

        void IThemeAware.ApplyTheme(bool dark)
        {
            ApplyColors();
            if (data != null)
                ShowData(data);
        }

        private void ApplyColors() => 
            BackColor = scroller.Appearance.BackColor = layout.BackColor = UiTheme.Workspace;

        // Veri arka planda okunur; o sırada yer tutucu iskelet görünür.
        private async Task LoadDataAsync()
        {
            try
            {
                DataSnapshot loaded = await Task.Run(() => new SnapshotService().Load());
                if (IsDisposed)
                    return;
                data = loaded;
                ShowData(loaded);
                skeleton.Visible = false;
            }
            catch (Exception exception)
            {
                if (IsDisposed)
                    return;
                skeleton.ShowMessage("Veriler okunamadı", ErrorMessages.From(exception) + "\nBağlantı düzelince Yenile'ye basın.");
                skeleton.Visible = data == null;
                SessionJournal.Error(ErrorMessages.From(exception));
            }
        }

        private void ShowData(DataSnapshot snapshot)
        {
            SuspendLayout();
            tiles.SetTiles(CreateTiles(snapshot));
            ArrangeLayout();
            map.ShowMissions(snapshot.Missions);

            SetBody(missionStatus, DashboardCharts.MissionBars(Statistics.CountByStatus(
                snapshot.Missions.Select(m => m.Status), DisplayText.MissionStatuses)));
            SetBody(droneStatus, DashboardCharts.DroneDoughnut(Statistics.CountByStatus(
                snapshot.Drones.Select(d => d.Status), DisplayText.DroneStatuses)));
            droneStatus.Note = $"{snapshot.Drones.Count} İHA";
            ShowRecent(snapshot);
            ResumeLayout(true);
        }

        private static void SetBody(CardPanel card, Control body)
        {
            foreach (Control old in card.Controls.Cast<Control>().ToList())
                old.Dispose();
            body.Dock = DockStyle.Fill;
            card.Controls.Add(body);
        }

        private void ShowRecent(DataSnapshot snapshot)
        {
            SetRecent(recentMissions, snapshot.Missions.OrderByDescending(m => m.PlannedStartDate).Take(6)
                    .Select(MissionRow.From).ToList(),
                new ColumnSpec(nameof(MissionRow.Name), "Görev"),
                new ColumnSpec(nameof(MissionRow.Location), "Konum"),
                new ColumnSpec(nameof(MissionRow.Status), "Durum"));
            SetRecent(recentFlights, snapshot.Flights.OrderByDescending(f => f.TakeoffTime).Take(6)
                    .Select(FlightRow.From).ToList(),
                new ColumnSpec(nameof(FlightRow.Drone), "İHA"),
                new ColumnSpec(nameof(FlightRow.Takeoff), "Kalkış", true),
                new ColumnSpec(nameof(FlightRow.State), "Durum"));
            SetRecent(recentLogs, snapshot.Logs.OrderByDescending(l => l.RecordedAt).Take(6)
                    .Select(LogRow.From).ToList(),
                new ColumnSpec(nameof(LogRow.Message), "Olay"),
                new ColumnSpec(nameof(LogRow.EventType), "Tür"));
        }

        // Küçük, salt okunur liste; satıra çift tıklayınca kayıt kendi sayfasında açılır.
        private void SetRecent(CardPanel card, System.Collections.IList rows, params ColumnSpec[] columns)
        {
            card.Note = rows.Count == 0 ? "" : $"son {rows.Count}";
            if (rows.Count == 0)
            {
                SetBody(card, DashboardCharts.Empty("Henüz kayıt yok"));
                return;
            }
            var (grid, view) = UiKit.CreateGrid(columns, searchable: false);
            view.OptionsSelection.EnableAppearanceFocusedRow = false;
            view.OptionsSelection.EnableAppearanceHideSelection = false;
            view.OptionsView.ShowIndicator = false;
            view.RowHeight = UiKit.Scale(28);
            view.ColumnPanelRowHeight = UiKit.Scale(28);
            foreach (DevExpress.XtraGrid.Columns.GridColumn column in view.Columns)
                column.MinWidth = UiKit.Scale(column.FieldName is "Status" or "State" or "EventType" ? 104 : 60);
            string target = card == recentMissions ? MissionsPage : card == recentFlights ? FlightsPage : LogsPage;
            view.DoubleClick += (sender, e) =>
            {
                if (view.GetFocusedRow() is IRow row)
                    navigateToRecord?.Invoke(target, row.Id);
            };
            grid.DataSource = rows;
            SetBody(card, grid);
        }

        private static IEnumerable<DashboardTile> CreateTiles(DataSnapshot data)
        {
            DateTime today = DateTime.Today;
            int landed = data.Flights.Count(f => f.LandingTime.HasValue);
            double minutes = Statistics.TotalFlightMinutes(data);
            int inMission = data.Drones.Count(d => d.Status == "In Mission");
            int maintenance = data.Drones.Count(d => d.IsInMaintenance);
            int running = Statistics.MissionsWithStatus(data, "In Progress");
            int incomplete = Statistics.IncompleteMissions(data);

            yield return new("Toplam İHA", $"{data.Drones.Count}",
                $"{data.Drones.Count(d => d.Status == "Available")} müsait · {maintenance} bakımda", AppIcons.DroneLine, DronesPage)
                { Accent = UiTheme.Blue600 };
            yield return new("Görevdeki İHA", $"{inMission}",
                data.Drones.Count == 0 ? "Kayıtlı İHA yok" : $"Filonun %{100.0 * inMission / data.Drones.Count:0}'i",
                AppIcons.Target, DronesPage) { Accent = UiTheme.Cyan };
            yield return new("Süren Görev", $"{running}",
                $"{Statistics.MissionsWithStatus(data, "Planned")} planlı görev bekliyor", AppIcons.Mission, MissionsPage)
                { Trend = Values(Trends.WeeklyMissions(data, TrendWeeks, today)), Accent = UiTheme.Violet600 };
            yield return new("Tamamlanmayan", $"{incomplete}",
                $"{Statistics.MissionsWithStatus(data, "Completed")} görev tamamlandı", AppIcons.Waiting, MissionsPage)
                { Accent = UiTheme.Amber600 };
            yield return new("Uçuş Kaydı", $"{data.Flights.Count}",
                $"{data.Flights.Count - landed} iniş bekliyor", AppIcons.Flight, FlightsPage)
                { Trend = Values(Trends.WeeklyFlights(data, TrendWeeks, today)), Accent = UiTheme.Green600 };
            yield return new("Toplam Uçuş Süresi", ShortDuration(minutes),
                landed == 0 ? "Tamamlanan uçuş yok" : $"Uçuş başına {minutes / landed:0} dk",
                AppIcons.Duration, FlightsPage)
                { Trend = Values(Trends.WeeklyMinutes(data, TrendWeeks, today)), Accent = UiTheme.Cyan };
        }

        private static double[] Values(IEnumerable<TrendPoint> points) => points.Select(p => p.Value).ToArray();

        // Karoya sığan kısa biçim: "12 sa 5 dk".
        private static string ShortDuration(double minutes)
        {
            TimeSpan span = TimeSpan.FromMinutes(Math.Round(minutes));
            return $"{(int)span.TotalHours} sa {span.Minutes} dk";
        }

        private void ShowMapInfo(Province? province, ProvinceMissions? group) => mapInfo.Show(() =>
        {
            if (province == null)
                return "<div class='page'><div class='muted'>Ayrıntı için haritada bir ile tıklayın.</div></div>";

            string missions = group == null
                ? "Bu ilde kayıtlı görev yok."
                : string.Join(" · ", group.Missions.Take(4).Select(m =>
                    $"{m.Name} ({DisplayText.Translate(DisplayText.MissionStatuses, m.Status)})"));
            return $"<div class='page'><div class='title'>{Html.Text(province.Name)}</div>" +
                   $"<div class='muted' style='margin-top: 4px;'>{Html.Text(missions)}</div></div>";
        });

        private static TableLayoutPanel Stack(Control top, Control bottom)
        {
            TableLayoutPanel column = new() { ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            column.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            column.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            top.Margin = bottom.Margin = new Padding(5);
            column.Controls.Add(top, 0, 0);
            column.Controls.Add(bottom, 0, 1);
            return column;
        }

        private static TableLayoutPanel Columns(params Control[] items)
        {
            TableLayoutPanel row = new() { ColumnCount = items.Length, RowCount = 1, Margin = Padding.Empty };
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < items.Length; i++)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / items.Length));
                items[i].Margin = new Padding(5);
                items[i].Dock = DockStyle.Fill;
                row.Controls.Add(items[i], i, 0);
            }
            return row;
        }

        private void Place(Control control, int column, int row)
        {
            control.Dock = DockStyle.Fill;
            if (control is CardPanel)
                control.Margin = new Padding(5);
            layout.Controls.Add(control, column, row);
        }

        private void ArrangeLayout()
        {
            // Sayfa kısa ise içerik ezilmez, dikey kaydırma açılır.
            Rectangle area = scroller.ClientRectangle;
            int width = area.Width - 2 * SideMargin;
            tiles.Arrange(width);
            int minimum = tiles.RequiredHeight + UiKit.Scale(MinimumContentHeight);
            if (minimum > area.Height - 2 * TopMargin)
                tiles.Arrange(width -= SystemInformation.VerticalScrollBarWidth);
            layout.RowStyles[0].Height = tiles.RequiredHeight + 6;

            int height = Math.Max(area.Height - 2 * TopMargin, minimum);
            scroller.AutoScrollMinSize = new Size(0, height > area.Height - 2 * TopMargin ? height + 2 * TopMargin : 0);
            layout.Bounds = new Rectangle(SideMargin, TopMargin + scroller.AutoScrollPosition.Y, width, height);
        }
    }
}

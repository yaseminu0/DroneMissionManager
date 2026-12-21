using DevExpress.XtraEditors;
using DevExpress.XtraTab;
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
        private readonly TableLayoutPanel layout = new() { ColumnCount = 2, RowCount = 4 };
        private readonly DashboardTiles tiles;
        private readonly TacticalMap map = new();
        private readonly HtmlView mapInfo = new() { Dock = DockStyle.Bottom, Height = 64 };
        private readonly SkeletonPanel skeleton = new() { Dock = DockStyle.Fill };
        private readonly XtraTabControl recent = new() { Dock = DockStyle.Fill };
        private readonly CardPanel activity = new("Haftalık Uçuş Sayısı") { Note = $"Son {TrendWeeks} hafta" };
        private readonly CardPanel missionStatus = new("Görev Durumları");
        private readonly CardPanel droneStatus = new("İHA Durumları");
        private readonly CardPanel gauges = new("Filo Göstergeleri") { Note = "Kayıtlı değerler" };
        private DataSnapshot? data;

        public DashboardPage(Action<string> navigate)
        {
            Dock = DockStyle.Fill;

            Commands = new List<PageCommand>
            {
                new("Veri", "Yenile", AppIcons.Refresh, async () => await LoadDataAsync())
                    { Hint = "Göstergeleri veritabanından yeniden hesaplar." },
                new("Hızlı Erişim", "Asistana Sor", AppIcons.Assistant, () => navigate(AssistantPage)),
                new("Hızlı Erişim", "Raporlar", AppIcons.Report, () => navigate(ReportsPage))
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32));

            tiles = new DashboardTiles(navigate) { Dock = DockStyle.Fill, Margin = Padding.Empty };
            layout.Controls.Add(tiles, 0, 0);
            layout.SetColumnSpan(tiles, 2);

            CardPanel mapCard = new("Görev Haritası", map) { Note = TacticalMap.Explanation, Margin = new Padding(5) };
            mapCard.Controls.Add(mapInfo);
            Place(activity, 0, 1);
            Place(mapCard, 1, 1);
            layout.SetRowSpan(mapCard, 2);
            Place(SideBySide(missionStatus, droneStatus), 0, 2);
            Place(new CardPanel("Son Kayıtlar", recent), 0, 3);
            Place(SideBySide(gauges, QuickActions(navigate)), 1, 3);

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
            BackColor = scroller.Appearance.BackColor = layout.BackColor = tiles.BackColor = UiTheme.Workspace;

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

            List<TrendPoint> weekly = Trends.WeeklyFlights(snapshot, TrendWeeks, DateTime.Today);
            SetBody(activity, weekly.Any(point => point.Value > 0)
                ? DashboardCharts.WeeklyColumns(weekly, "uçuş")
                : DashboardCharts.Empty($"Son {TrendWeeks} haftada uçuş kaydı yok"));

            SetBody(missionStatus, DashboardCharts.MissionBars(Statistics.CountByStatus(
                snapshot.Missions.Select(m => m.Status), DisplayText.MissionStatuses)));
            SetBody(droneStatus, DashboardCharts.DroneDoughnut(Statistics.CountByStatus(
                snapshot.Drones.Select(d => d.Status), DisplayText.DroneStatuses)));
            SetBody(gauges, DashboardCharts.FleetGauges(snapshot));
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
            int selected = Math.Max(0, recent.SelectedTabPageIndex);
            foreach (XtraTabPage page in recent.TabPages.ToList())
                page.Dispose();
            recent.TabPages.Clear();

            AddRecent("Görevler", snapshot.Missions.OrderByDescending(m => m.Id).Take(5)
                    .Select(MissionRow.From).ToList(),
                new ColumnSpec(nameof(MissionRow.Name), "Görev"),
                new ColumnSpec(nameof(MissionRow.Location), "Konum"),
                new ColumnSpec(nameof(MissionRow.Status), "Durum"));
            AddRecent("Uçuşlar", snapshot.Flights.OrderByDescending(f => f.TakeoffTime).Take(5)
                    .Select(FlightRow.From).ToList(),
                new ColumnSpec(nameof(FlightRow.Drone), "İHA"),
                new ColumnSpec(nameof(FlightRow.Takeoff), "Kalkış", true),
                new ColumnSpec(nameof(FlightRow.State), "İniş durumu"));
            AddRecent("Günlükler", snapshot.Logs.OrderByDescending(l => l.RecordedAt).Take(5)
                    .Select(LogRow.From).ToList(),
                new ColumnSpec(nameof(LogRow.RecordedAt), "Tarih", true),
                new ColumnSpec(nameof(LogRow.Message), "Açıklama"),
                new ColumnSpec(nameof(LogRow.EventType), "Tür"));
            recent.SelectedTabPageIndex = selected;
        }

        private void AddRecent(string title, System.Collections.IList rows, params ColumnSpec[] columns)
        {
            XtraTabPage page = new() { Text = $"{title} ({rows.Count})" };
            if (rows.Count == 0)
            {
                page.Controls.Add(DashboardCharts.Empty("Henüz kayıt yok"));
            }
            else
            {
                var (grid, view) = UiKit.CreateGrid(columns, searchable: false);
                view.OptionsSelection.EnableAppearanceFocusedRow = false;   // yalnızca okunur liste
                view.OptionsSelection.EnableAppearanceHideSelection = false;
                view.RowHeight = 30;
                view.ColumnPanelRowHeight = 32;
                grid.DataSource = rows;
                page.Controls.Add(grid);
            }
            recent.TabPages.Add(page);
        }

        private static IEnumerable<DashboardTile> CreateTiles(DataSnapshot data)
        {
            DateTime today = DateTime.Today;
            int completed = Statistics.MissionsWithStatus(data, "Completed");
            int landed = data.Flights.Count(f => f.LandingTime.HasValue);
            double minutes = Statistics.TotalFlightMinutes(data);
            double completedShare = data.Missions.Count == 0 ? 0 : (double)completed / data.Missions.Count;

            yield return new("Toplam İHA", $"{data.Drones.Count}",
                $"{data.Drones.Count(d => d.Status == "Available")} müsait", AppIcons.Drone, DronesPage);
            yield return new("Aktif İHA", $"{Statistics.ActiveDrones(data)}",
                $"{data.Drones.Count(d => d.Status == "Maintenance")} bakımda", AppIcons.Healthy, MaintenancePage);
            yield return new("Toplam Görev", $"{data.Missions.Count}",
                $"{Statistics.MissionsWithStatus(data, "In Progress")} devam ediyor", AppIcons.Mission, MissionsPage)
                { Trend = Values(Trends.WeeklyMissions(data, TrendWeeks, today)) };
            yield return new("Tamamlanan", $"{completed}",
                $"Tamamlanma {completedShare:P0}", AppIcons.Report, MissionsPage);
            yield return new("Bekleyen", $"{Statistics.MissionsWithStatus(data, "Planned")}",
                "Planlanmış görev", AppIcons.Waiting, MissionsPage);
            yield return new("Uçuş Kaydı", $"{data.Flights.Count}",
                $"{data.Flights.Count - landed} iniş bekliyor", AppIcons.Flight, FlightsPage)
                { Trend = Values(Trends.WeeklyFlights(data, TrendWeeks, today)) };
            yield return new("Toplam Süre", ShortDuration(minutes),
                landed == 0 ? "Tamamlanan uçuş yok" : $"Ortalama {minutes / landed:0} dk",
                AppIcons.Duration, FlightsPage)
                { Trend = Values(Trends.WeeklyMinutes(data, TrendWeeks, today)) };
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

        private static CardPanel QuickActions(Action<string> navigate)
        {
            TableLayoutPanel buttons = new() { ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
            foreach (var (text, page) in new[]
            {
                ("İHA filosu", DronesPage), ("Görev planla", MissionsPage),
                ("Uçuş kaydet", FlightsPage), ("Günlük ekle", LogsPage)
            })
            {
                buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
                var button = UiKit.CreateButton(text, () => navigate(page), page == MissionsPage ? "primary" : "secondary");
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(0, 3, 0, 3);
                buttons.Controls.Add(button);
            }
            return new CardPanel("Hızlı İşlemler", buttons);
        }

        private void Place(Control control, int column, int row)
        {
            control.Dock = DockStyle.Fill;
            if (control is CardPanel)
                control.Margin = new Padding(5);
            layout.Controls.Add(control, column, row);
        }

        private static TableLayoutPanel SideBySide(Control left, Control right)
        {
            TableLayoutPanel row = new() { ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Margin = right.Margin = new Padding(5);
            row.Controls.Add(left, 0, 0);
            row.Controls.Add(right, 1, 0);
            return row;
        }

        private void ArrangeLayout()
        {
            // Sayfa kısa ise içerik ezilmez, dikey kaydırma açılır.
            Rectangle area = scroller.ClientRectangle;
            int width = area.Width - 2 * SideMargin;
            tiles.ArrangeTiles(width);
            int minimum = tiles.RequiredHeight + UiKit.Scale(MinimumContentHeight);
            if (minimum > area.Height - 2 * TopMargin)
                tiles.ArrangeTiles(width -= SystemInformation.VerticalScrollBarWidth);
            layout.RowStyles[0].Height = tiles.RequiredHeight + 6;

            int height = Math.Max(area.Height - 2 * TopMargin, minimum);
            scroller.AutoScrollMinSize = new Size(0, height > area.Height - 2 * TopMargin ? height + 2 * TopMargin : 0);
            layout.Bounds = new Rectangle(SideMargin, TopMargin + scroller.AutoScrollPosition.Y, width, height);
        }
    }
}

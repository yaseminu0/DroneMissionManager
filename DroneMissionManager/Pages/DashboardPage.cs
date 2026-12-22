using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages
{
    // Tüm rakamlar, grafikler ve harita PostgreSQL kayıtlarından hesaplanır.
    // Bölümler birbirine bağlıdır: gösterge kartı, sütun grafiği veya harita seçimi
    // Son Görevler tablosunu ve haritayı birlikte süzer.
    public sealed class DashboardPage : XtraUserControl, ICommandPage, IThemeAware
    {
        private const string DronesPage = "İHA Yönetimi";
        private const string MissionsPage = "Görev Yönetimi";
        private const string FlightsPage = "Uçuş Kayıtları";
        private const string LogsPage = "Uçuş Günlükleri";
        private const string AssistantPage = "Yapay Zekâ Asistanı";
        private const string ReportsPage = "Raporlar";
        private const int TrendWeeks = 10;
        private const int SideMargin = 14;
        private const int TopMargin = 6;
        private const int MiddleMinimum = 300;     // küçük pencerede sayfa kaydırılır
        private const int BottomHeight = 192;       // alttaki üç kart: dört satır sığar
        private static readonly string[] StatusOrder = { "Planned", "In Progress", "Completed", "Cancelled" };

        private readonly XtraScrollableControl scroller = new() { Dock = DockStyle.Fill };
        private readonly TableLayoutPanel layout = new() { ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        private readonly TableLayoutPanel middle = new() { ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        private readonly TableLayoutPanel side = new() { ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        private readonly TableLayoutPanel bottom = new() { ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        private readonly KpiDeck deck = new() { Dock = DockStyle.Fill, Margin = new Padding(UiKit.Scale(6), 0, UiKit.Scale(6), 0) };
        private readonly OperationsMap map = new();
        private readonly StatusBars bars = new();
        private readonly FleetDonut donut = new();
        private readonly RecentList missionList = new();
        private readonly RecentList flightList = new();
        private readonly EventTimeline timeline = new();
        private readonly DashCard mapCard;
        private readonly DashCard barsCard;
        private readonly DashCard donutCard;
        private readonly DashCard missionCard;
        private readonly DashCard flightCard;
        private readonly DashCard timelineCard;
        private readonly Panel placeholder = new() { Dock = DockStyle.Fill };
        private readonly SkeletonPanel skeleton = new() { Dock = DockStyle.Fill };
        private readonly System.Windows.Forms.Timer refresh = new() { Interval = 60_000 };
        private readonly System.Windows.Forms.Timer grow = new() { Interval = 15 };
        private readonly Action<string, int>? navigateToRecord;
        private DataSnapshot? data;
        private string? statusFilter;
        private Province? provinceFilter;
        private bool fullscreen;
        private Rectangle growFrom;
        private Rectangle growTo;
        private long growStart;
        private bool loading;

        public DashboardPage(Action<string> navigate, Action<string, int>? openRecord = null, Action<string>? createRecord = null)
        {
            navigateToRecord = openRecord;
            Dock = DockStyle.Fill;

            // Hızlı eylemler: yetkisi olmayan kullanıcıya kayıt ekleme düğmesi gösterilmez.
            List<PageCommand> commands = new();
            if (createRecord != null && Security.UserSession.CanEdit(Security.AppArea.Missions))
                commands.Add(new("Hızlı İşlem", "Yeni Görev", AppIcons.Add, () => createRecord(MissionsPage))
                    { Hint = "Görev Yönetimi sayfasını boş görev formuyla açar." });
            if (createRecord != null && Security.UserSession.CanEdit(Security.AppArea.Drones))
                commands.Add(new("Hızlı İşlem", "Yeni İHA", AppIcons.Add, () => createRecord(DronesPage))
                    { Hint = "İHA Yönetimi sayfasını boş İHA formuyla açar." });
            commands.Add(new("Hızlı İşlem", "Asistana Sor", AppIcons.Assistant, () => navigate(AssistantPage))
                { Hint = "Yapay zekâ asistanını açar; sayım soruları veritabanından yanıtlanır." });
            commands.Add(new("Veri", "Yenile", AppIcons.Refresh, async () => await LoadDataAsync())
                { Hint = "Göstergeleri veritabanından yeniden hesaplar. Sayfa açıkken her dakika kendiliğinden yenilenir." });
            commands.Add(new("Veri", "Raporlar", AppIcons.Report, () => navigate(ReportsPage))
                { Hint = "PDF, Excel ve CSV raporlarını hazırlar." });
            Commands = commands;

            mapCard = new DashCard("Operasyon Haritası (Türkiye)", AppIcons.Map, map, 8);
            barsCard = new DashCard("Görev Durumları", AppIcons.Mission, bars, 10);
            donutCard = new DashCard("Filo Durumu", AppIcons.DroneLine, donut, 10);
            missionCard = new DashCard("Son Görevler", AppIcons.Mission, missionList, 8);
            flightCard = new DashCard("Son Uçuşlar", AppIcons.Flight, flightList, 8);
            timelineCard = new DashCard("Canlı Olay Zaman Tüneli", AppIcons.Timeline, timeline, 8);
            barsCard.Note = "Tıklayın: tabloyu süzer";

            // Üstte göstergeler; ortada Türkiye haritası ve durum grafikleri; altta son kayıtlar.
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, UiKit.Scale(122)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, UiKit.Scale(BottomHeight)));
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            middle.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++)
                bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3));
            foreach (TableLayoutPanel panel in new[] { middle, side, bottom })
                panel.Dock = DockStyle.Fill;

            side.Controls.Add(barsCard, 0, 0);
            side.Controls.Add(donutCard, 0, 1);
            middle.Controls.Add(mapCard, 0, 0);
            middle.Controls.Add(side, 1, 0);
            bottom.Controls.Add(missionCard, 0, 0);
            bottom.Controls.Add(flightCard, 1, 0);
            bottom.Controls.Add(timelineCard, 2, 0);
            layout.Controls.Add(deck, 0, 0);
            layout.Controls.Add(middle, 0, 1);
            layout.Controls.Add(bottom, 0, 2);

            scroller.Controls.Add(layout);
            Controls.Add(scroller);
            Controls.Add(skeleton);
            skeleton.BringToFront();

            deck.SelectionChanged += OnKpiSelected;
            deck.OpenRequested += page => navigate(page);
            bars.StatusClicked += code =>
            {
                deck.Select(null);
                ClearHighlights();
                SetStatusFilter(code);
            };
            map.ProvinceChanged += province =>
            {
                provinceFilter = province;
                ApplyFilters();
            };
            map.MissionOpened += id => navigateToRecord?.Invoke(MissionsPage, id);
            map.FullscreenToggled += ToggleFullscreen;
            missionList.Opened += id => navigateToRecord?.Invoke(MissionsPage, id);
            flightList.Opened += id => navigateToRecord?.Invoke(FlightsPage, id);
            timeline.Opened += (page, id) => navigateToRecord?.Invoke(page, id);
            missionCard.ChipClosed += () =>
            {
                deck.Select(null);
                ClearHighlights();
                statusFilter = null;
                provinceFilter = null;
                map.SelectProvince(null, zoom: false);
                ApplyFilters();
            };
            grow.Tick += (sender, e) => StepFullscreen();
            refresh.Tick += async (sender, e) =>
            {
                if (Visible && !loading)
                    await LoadDataAsync();
            };

            ApplyColors();
            scroller.Resize += (sender, e) => ArrangeLayout();
            Resize += (sender, e) =>
            {
                if (fullscreen && !grow.Enabled)
                    mapCard.Bounds = FullBounds();
            };
            Load += async (sender, e) =>
            {
                await LoadDataAsync();
                refresh.Start();
            };
        }

        public IReadOnlyList<PageCommand> Commands { get; }

        // Panel komutları her zaman etkindir; olay yalnızca arayüz sözleşmesi içindir.
        event EventHandler? ICommandPage.CommandStateChanged { add { } remove { } }

        void IThemeAware.ApplyTheme(bool dark)
        {
            ApplyColors();
            foreach (Control control in new Control[] { deck, map, bars, donut, missionList, flightList, timeline })
                control.Invalidate();
            if (data != null)
                ShowData(data);
        }

        private void ApplyColors()
        {
            BackColor = scroller.Appearance.BackColor = UiTheme.Workspace;
            foreach (Control panel in new Control[] { layout, middle, side, bottom, placeholder })
                panel.BackColor = UiTheme.Workspace;
            foreach (DashCard card in new[] { mapCard, barsCard, donutCard, missionCard, flightCard, timelineCard })
                card.ApplyTheme(UiTheme.IsDark);
        }

        // Veri arka planda okunur; ilk açılışta yer tutucu iskelet görünür.
        private async Task LoadDataAsync()
        {
            loading = true;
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
            finally
            {
                loading = false;
            }
        }

        private void ShowData(DataSnapshot snapshot)
        {
            DateTime now = DateTime.Now;
            deck.SetCards(CreateCards(snapshot));
            ArrangeLayout();
            map.SetMissions(snapshot.Missions);

            bars.SetCounts(StatusOrder.Select(code => (code, Dash.StatusText(code),
                snapshot.Missions.Count(m => m.Status == code), Dash.StatusColor(code))));
            int total = snapshot.Missions.Count;
            barsCard.Note = total == 0 ? "Henüz görev yok" : $"{total} görev · tıklayın: süzer";

            int inMission = snapshot.Drones.Count(d => d.Status == "In Mission");
            donut.SetParts(DisplayText.DroneStatuses.Keys
                .Select(code => (Code: code, Count: snapshot.Drones.Count(d => d.Status == code)))
                .Where(x => x.Count > 0 || x.Code is "Available" or "In Mission" or "Maintenance")
                .Select(x => (DisplayText.DroneStatuses[x.Code], x.Count, DroneColor(x.Code))),
                $"{inMission} görevde");
            donutCard.Note = $"{snapshot.Drones.Count} İHA";

            ApplyFilters();

            List<Flight> flights = snapshot.Flights.OrderByDescending(f => f.TakeoffTime).Take(12).ToList();
            flightList.SetItems(flights.Select(f =>
            {
                bool landed = f.LandingTime.HasValue;
                return new ListItem(f.Id, f.Drone?.Model ?? "İHA", Dash.Date(f.TakeoffTime.ToLocalTime()),
                    landed ? FlightRow.Landed : FlightRow.InAir, landed ? Dash.Active : Dash.Planned, landed ? "✓" : "")
                {
                    Tip = $"{f.Drone?.DisplayName ?? "İHA"}\nGörev: {f.Mission?.Name ?? "Göreve atanmamış"}" +
                          (landed ? $"\nSüre: {DisplayText.Duration(f.DurationMinutes)}" : "\nİniş zamanı henüz girilmedi")
                };
            }), "Henüz uçuş kaydı bulunmuyor", AppIcons.Flight);
            flightCard.Note = flights.Count == 0 ? "" : $"son {flights.Count}";

            List<TimelineItem> events = BuildEvents(snapshot, now);
            timeline.SetItems(events);
            timelineCard.Note = events.Count == 0 ? "" : "otomatik";
        }

        // Zaman tüneli: kayıtlı günlük olayları ile kalkış ve iniş zamanları (geçmiş olaylar).
        private static List<TimelineItem> BuildEvents(DataSnapshot snapshot, DateTime now)
        {
            List<TimelineItem> items = new();
            foreach (FlightLog log in snapshot.Logs)
            {
                string type = DisplayText.Translate(DisplayText.EventTypes, log.EventType);
                Color color = log.EventType switch
                {
                    "Warning" => Dash.Attention,
                    "Error" => Dash.Cancelled,
                    "Status Change" => Dash.Active,
                    "System Event" => UiTheme.TextSecondaryDark,
                    _ => Dash.Planned
                };
                string? drone = log.Flight?.Drone?.Model;
                items.Add(new TimelineItem(log.RecordedAt.ToLocalTime(), (drone != null ? drone + ": " : "") + log.Message, color, LogsPage, log.Id)
                    { Tip = $"{type} · Uçuş #{log.FlightId}\n{log.Message}" });
            }
            foreach (Flight flight in snapshot.Flights)
            {
                string drone = flight.Drone?.Model ?? "İHA";
                string mission = flight.Mission == null ? "" : $" · {flight.Mission.Name}";
                items.Add(new TimelineItem(flight.TakeoffTime.ToLocalTime(), $"{drone} kalkış yaptı{mission}", Dash.Active, FlightsPage, flight.Id)
                    { Tip = $"Uçuş #{flight.Id} · kalkış kaydı" });
                if (flight.LandingTime is DateTime landing)
                    items.Add(new TimelineItem(landing.ToLocalTime(), $"{drone} iniş yaptı · {DisplayText.Duration(flight.DurationMinutes)}",
                        Dash.Active, FlightsPage, flight.Id) { Tip = $"Uçuş #{flight.Id} · iniş kaydı" });
            }
            return items.Where(i => i.When <= now.AddMinutes(1)).OrderByDescending(i => i.When).Take(20).ToList();
        }

        private static Color DroneColor(string code) => code switch
        {
            "Available" => Dash.Active,
            "In Mission" => Dash.Planned,
            "Maintenance" => Dash.Attention,
            "Maintenance Planned" => UiTheme.Violet600,
            "Maintenance Test" => UiTheme.Blue600,
            _ => Dash.Mix(UiTheme.Green600, UiTheme.Cyan, 0.5)
        };

        // ---- Süzgeçler ----
        private void OnKpiSelected(string? key)
        {
            ClearHighlights();
            statusFilter = null;
            switch (key)
            {
                case "drones":
                    donutCard.Highlighted = true;
                    break;
                case "inMission":
                    donutCard.Highlighted = true;
                    donut.Highlight(DisplayText.DroneStatuses["In Mission"]);
                    statusFilter = "In Progress";
                    break;
                case "missions":
                    barsCard.Highlighted = true;
                    statusFilter = "In Progress";
                    break;
                case "flight":
                    flightCard.Highlighted = true;
                    timelineCard.Highlighted = true;
                    break;
            }
            ApplyFilters();
        }

        private void ClearHighlights()
        {
            foreach (DashCard card in new[] { mapCard, barsCard, donutCard, flightCard, timelineCard })
                card.Highlighted = false;
            donut.Highlight(null);
        }

        private void SetStatusFilter(string? code)
        {
            statusFilter = code;
            ApplyFilters();
            if (code != null)
                missionCard.Flash();
        }

        private void ApplyFilters()
        {
            if (data == null)
                return;
            DateTime now = DateTime.Now;
            IEnumerable<Mission> query = data.Missions;
            if (statusFilter != null)
                query = query.Where(m => m.Status == statusFilter);
            if (provinceFilter != null)
                query = query.Where(m => ProvinceCatalog.Locate(m.Location)?.Province.Name == provinceFilter.Name);
            List<Mission> rows = query.OrderByDescending(m => m.PlannedStartDate).Take(12).ToList();
            missionList.SetItems(rows.Select(m =>
            {
                string destination = ProvinceCatalog.SplitRoute(m.Location).Destination;
                string? reason = Dash.AttentionReason(m, now);
                return new ListItem(m.Id, m.Name, destination.Length == 0 ? "—" : destination, Dash.StatusText(m.Status),
                    Dash.StatusColor(m.Status), m.Status switch { "Completed" => "✓", "Cancelled" => "✕", _ => "" })
                {
                    Live = m.Status == "In Progress",
                    Tip = $"{m.Name}\nKonum: {m.Location}\nİHA: {m.Drone?.DisplayName ?? "Atanmadı"}\n" +
                          $"Plan: {m.PlannedStartDate:dd.MM.yyyy HH:mm} – {m.PlannedEndDate:dd.MM.yyyy HH:mm}" +
                          (reason != null ? $"\nDikkat: {reason}" : "")
                };
            }), statusFilter != null || provinceFilter != null ? "Bu süzgece uyan görev yok" : "Henüz görev kaydı bulunmuyor", AppIcons.Mission);

            List<string> parts = new();
            if (statusFilter != null)
                parts.Add(Dash.StatusText(statusFilter));
            if (provinceFilter != null)
                parts.Add(provinceFilter.Name);
            if (parts.Count > 0)
                missionCard.ShowChip(string.Join(" · ", parts));
            else
                missionCard.Note = rows.Count == 0 ? "" : $"son {rows.Count}";
            missionCard.Highlighted = parts.Count > 0;

            string? status = statusFilter;
            map.SetFilter(status == null ? null : m => m.Status == status);
            bars.Select(statusFilter);
        }

        // ---- Gösterge kartları ----
        private static IEnumerable<KpiCard> CreateCards(DataSnapshot data)
        {
            DateTime today = DateTime.Today;
            int drones = data.Drones.Count;
            int available = data.Drones.Count(d => d.Status == "Available");
            int inMission = data.Drones.Count(d => d.Status == "In Mission");
            int maintenance = data.Drones.Count(d => d.IsInMaintenance);
            int other = drones - available - inMission - maintenance;
            int running = Statistics.MissionsWithStatus(data, "In Progress");
            int planned = Statistics.MissionsWithStatus(data, "Planned");
            int incomplete = Statistics.IncompleteMissions(data);
            int landed = data.Flights.Count(f => f.LandingTime.HasValue);
            double minutes = Statistics.TotalFlightMinutes(data);
            List<TrendPoint> missionWeeks = Trends.WeeklyMissions(data, TrendWeeks, today);
            List<TrendPoint> minuteWeeks = Trends.WeeklyMinutes(data, TrendWeeks, today);
            int missionsThisWeek = (int)missionWeeks[^1].Value;
            double minutesThisWeek = minuteWeeks[^1].Value;
            const string Click = "Tıklayın: aşağıda ilgili bölümü vurgular · Çift tıklayın: ";

            yield return new KpiCard("drones", "Toplam İHA", $"{drones}", $"{available} müsait · {maintenance} bakımda", UiTheme.Cyan, DronesPage)
            {
                Visual = KpiVisual.Segments,
                Segments = new List<(string, int, Color)>
                {
                    ("Müsait", available, Dash.Active), ("Görevde", inMission, Dash.Planned),
                    ("Bakımda", maintenance, Dash.Attention), ("Diğer", other, UiTheme.TextSecondaryDark)
                },
                Hint = "Durum dağılımı: müsait · görevde · bakımda\n" + Click + "İHA Yönetimi"
            };
            double share = drones == 0 ? 0 : (double)inMission / drones;
            yield return new KpiCard("inMission", "Görevdeki İHA", $"{inMission}",
                drones == 0 ? "Kayıtlı İHA yok" : $"Filonun {Dash.Percent(Math.Round(share * 100))}'i görevde", UiTheme.Blue600, DronesPage)
            {
                Visual = KpiVisual.Ring,
                Ratio = share,
                Badge = drones == 0 ? "" : $"{Dash.Percent(Math.Round(share * 100))} aktif",
                Hint = "İHA kaydındaki duruma göre (canlı bağlantı değildir)\n" + Click + "İHA Yönetimi"
            };
            yield return new KpiCard("missions", "Süren Görev", $"{running}", $"{planned} planlı · {incomplete} tamamlanmamış", UiTheme.Green600, MissionsPage)
            {
                Trend = missionWeeks.Select(p => p.Value).ToList(),
                Badge = missionsThisWeek > 0 ? $"+{missionsThisWeek} bu hafta" : "",
                Hint = $"Eğilim: son {TrendWeeks} haftada başlayan görevler\n" + Click + "Görev Yönetimi"
            };
            yield return new KpiCard("flight", "Toplam Uçuş Süresi", ShortDuration(minutes),
                landed == 0 ? "Tamamlanan uçuş yok" : $"{data.Flights.Count} uçuş · uçuş başına {minutes / landed:0} dk",
                Dash.Mix(UiTheme.Cyan, UiTheme.Blue600, 0.45), FlightsPage)
            {
                Trend = minuteWeeks.Select(p => p.Value).ToList(),
                Badge = minutesThisWeek >= 1 ? $"+{ShortDuration(minutesThisWeek)} bu hafta" : "",
                Hint = $"Eğilim: son {TrendWeeks} haftanın uçuş dakikası\n" + Click + "Uçuş Kayıtları"
            };
        }

        // Karta sığan kısa biçim: "12 sa 5 dk" (bir saatten kısa ise "45 dk").
        private static string ShortDuration(double minutes)
        {
            TimeSpan span = TimeSpan.FromMinutes(Math.Round(minutes));
            return span.TotalHours >= 1 ? $"{(int)span.TotalHours} sa {span.Minutes} dk" : $"{span.Minutes} dk";
        }

        // ---- Tam ekran harita ----
        private Rectangle FullBounds() => Rectangle.Inflate(ClientRectangle, -UiKit.Scale(10), -UiKit.Scale(8));

        private void ToggleFullscreen()
        {
            if (grow.Enabled)
                return;
            if (!fullscreen)
            {
                Rectangle start = RectangleToClient(mapCard.RectangleToScreen(mapCard.ClientRectangle));
                middle.SuspendLayout();
                middle.Controls.Remove(mapCard);
                placeholder.Margin = mapCard.Margin;
                middle.Controls.Add(placeholder, 0, 0);
                middle.ResumeLayout();
                mapCard.Dock = DockStyle.None;
                mapCard.Bounds = start;
                Controls.Add(mapCard);
                mapCard.BringToFront();
                fullscreen = true;
                map.Fullscreen = true;
                Animate(start, FullBounds());
                map.Focus();
            }
            else
            {
                fullscreen = false;
                map.Fullscreen = false;
                Rectangle target = RectangleToClient(placeholder.RectangleToScreen(placeholder.ClientRectangle));
                Animate(mapCard.Bounds, target);
            }
        }

        private void Animate(Rectangle from, Rectangle to)
        {
            growFrom = from;
            growTo = to;
            growStart = Environment.TickCount64;
            grow.Start();
        }

        private void StepFullscreen()
        {
            float t = Math.Min(1, (Environment.TickCount64 - growStart) / 240F);
            float e = Dash.EaseOut(t);
            mapCard.Bounds = new Rectangle(
                (int)(growFrom.X + (growTo.X - growFrom.X) * e), (int)(growFrom.Y + (growTo.Y - growFrom.Y) * e),
                (int)(growFrom.Width + (growTo.Width - growFrom.Width) * e), (int)(growFrom.Height + (growTo.Height - growFrom.Height) * e));
            if (t < 1)
                return;
            grow.Stop();
            if (!fullscreen)
            {
                // Kart yerine döner.
                Controls.Remove(mapCard);
                middle.SuspendLayout();
                middle.Controls.Remove(placeholder);
                mapCard.Dock = DockStyle.Fill;
                middle.Controls.Add(mapCard, 0, 0);
                middle.ResumeLayout();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && fullscreen)
            {
                ToggleFullscreen();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ArrangeLayout()
        {
            // Sayfa kısa ise içerik ezilmez, dikey kaydırma açılır.
            Rectangle area = scroller.ClientRectangle;
            int width = area.Width - 2 * SideMargin;
            deck.Arrange(width - UiKit.Scale(12));
            int bottomHeight = UiKit.Scale(BottomHeight);
            int minimum = deck.RequiredHeight + bottomHeight + UiKit.Scale(MiddleMinimum);
            if (minimum > area.Height - 2 * TopMargin)
                deck.Arrange((width -= SystemInformation.VerticalScrollBarWidth) - UiKit.Scale(12));
            layout.RowStyles[0].Height = deck.RequiredHeight;
            layout.RowStyles[2].Height = bottomHeight;

            int height = Math.Max(area.Height - 2 * TopMargin, minimum);
            scroller.AutoScrollMinSize = new Size(0, height > area.Height - 2 * TopMargin ? height + 2 * TopMargin : 0);
            layout.Bounds = new Rectangle(SideMargin, TopMargin + scroller.AutoScrollPosition.Y, width, height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refresh.Dispose();
                grow.Dispose();
                if (fullscreen || mapCard.Parent == this)
                    mapCard.Dispose();
                placeholder.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

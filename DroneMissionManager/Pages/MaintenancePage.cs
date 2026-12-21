using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages
{
    // Kanban panosu: Filoda → Bakım Planlandı → Bakımda → Test Aşamasında → Bakımı Tamamlandı.
    // Kart başka sütuna sürüklenince İHA'nın durumu veritabanında değişir. Öncelik etiketi
    // kayıtlardan hesaplanır (batarya, hata günlükleri, bekleyen görev); elle girilmez.
    public sealed class MaintenancePage : XtraUserControl, ICommandPage, IRecordPage, IThemeAware
    {
        // Sürükleme sırasında TileView durum alanını değiştirebilmelidir.
        private sealed class DroneCard : IRow
        {
            public int Id { get; init; }
            public string Model { get; init; } = "";
            public string SerialNumber { get; init; } = "";
            public double Battery { get; init; }
            public string Status { get; init; } = "";
            public string Lane { get; set; } = "";
            public string Usage { get; init; } = "";
            public string Priority { get; init; } = "";
            public StatusKind PriorityKind { get; init; }
            public string BatteryText => $"Batarya %{Battery:0}";
        }

        private const string FleetLane = "Filoda";
        private static readonly string[] MaintenanceCodes = { "Maintenance Planned", "Maintenance", "Maintenance Test", "Maintenance Completed" };

        // Sütun → kaydedilecek durum. Filoya dönen İHA müsait olur.
        private static string LaneOf(string code) => MaintenanceCodes.Contains(code) ? DisplayText.DroneStatuses[code] : FleetLane;
        private static string CodeOfLane(string lane) => lane == FleetLane ? "Available" : StatusCode(lane);

        private const string Body = """
            <div class='cell'><div class='kanban' id='card'><div class='strip' id='strip'></div><div class='inner'>
              <div class='title name'>${Model}</div>
              <div class='row between'><div class='muted name'>${SerialNumber}</div><div class='muted' style='margin-left: 6px;'>${Usage}</div></div>
              <div class='row between' style='margin-top: 8px;'><div class='badge' id='priority'>${Priority}</div><div class='muted name' style='margin-left: 8px;'>${Status}</div></div>
              <div class='name' style='margin-top: 8px;'><b>${BatteryText}</b></div>
              <div class='track' id='battery' style='margin-top: 4px;'></div>
            </div></div></div>
            """;

        private const string Styles = """
            .cell { width: 100%; height: 100%; display: flex; flex-direction: row; }
            .kanban { flex-grow: 1; margin: 1px 3px 3px 1px; display: flex; flex-direction: row; background-color: %raised%; border: 1px solid %border%; border-radius: 10px; font-size: 13px; color: %text%; }
            .inner { flex-grow: 1; padding: 11px 12px 11px 10px; display: flex; flex-direction: column; }
            .strip { width: 4px; min-width: 4px; min-height: 120px; margin: 12px 0px 12px 9px; border-radius: 2px; background-color: %border%; }
            .stripCritical { background-color: %critical%; } .stripWarning { background-color: %warning%; } .stripNeutral { background-color: %info%; }
            .kanban:hover { border: 1px solid %info%; }
            .normal { background-color: %raised%; }
            .selected { border: 1px solid %info%; background-color: %selected%; }
            .name { text-overflow: ellipsis; overflow: hidden; white-space: nowrap; }
            """;

        private readonly DroneRepository repository = new();
        private readonly GridControl grid = new() { Dock = DockStyle.Fill };
        private readonly TileView board;
        private readonly DetailPanel details = new(
            "Bir İHA kartına tıklayın. Kartı başka sütuna sürükleyerek durumunu değiştirebilirsiniz.");
        private readonly PageCommand toMaintenance;
        private readonly PageCommand toAvailable;
        private readonly Action refreshButtons;
        private DataSnapshot? data;
        private DroneCard? selected;

        public MaintenancePage()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(16, 10, 16, 12);

            PageCommand plan = new("Bakım", "Bakım Planla", AppIcons.Calendar, () => MoveSelected("Maintenance Planned"))
                { Hint = "Seçili İHA için bakım planlar; İHA henüz filodadır.", CanExecute = () => CanMoveTo("Maintenance Planned") };
            toMaintenance = new("Bakım", "Bakıma Al", AppIcons.Maintenance, () => MoveSelected("Maintenance"))
                { Hint = "Seçili İHA'yı bakıma alır.", CanExecute = () => CanMoveTo("Maintenance") };
            PageCommand test = new("Bakım", "Teste Al", AppIcons.Gauge, () => MoveSelected("Maintenance Test"))
                { Hint = "Bakımı biten İHA'yı test aşamasına alır.", CanExecute = () => CanMoveTo("Maintenance Test") };
            PageCommand finish = new("Bakım", "Bakımı Bitir", AppIcons.Check, () => MoveSelected("Maintenance Completed"))
                { Hint = "Bakım ve testin tamamlandığını kaydeder.", CanExecute = () => CanMoveTo("Maintenance Completed") };
            toAvailable = new("Bakım", "Hizmete Al", AppIcons.Healthy, () => MoveSelected("Available"))
                { Hint = "Seçili İHA'yı müsait durumuna getirir.", CanExecute = () => CanMoveTo("Available") };
            Commands = new List<PageCommand>
            {
                plan, toMaintenance, test, finish, toAvailable,
                new("Veri", "Yenile", AppIcons.Refresh, () => Reload())
                    { Hint = "Kayıtları veritabanından yeniden okur." }
            };

            board = CardViews.Create(grid, nameof(DroneCard.Model), nameof(DroneCard.SerialNumber),
                nameof(DroneCard.Battery), nameof(DroneCard.Status), nameof(DroneCard.Lane), nameof(DroneCard.Usage),
                nameof(DroneCard.BatteryText), nameof(DroneCard.Priority));
            grid.MainView = board;
            ConfigureBoard();

            // Ayrıntı panelinde iş akışının bir sonraki adımı ve "Hizmete Al" yer alır.
            PageCommand next = new("Bakım", "Sonraki Aşama", AppIcons.Next, () => MoveSelected(NextStage(selected!)))
                { Hint = "Bakım akışında bir sonraki aşamaya geçirir.", CanExecute = () => selected != null && UserSessionCanEdit };
            Action refreshNext = details.AddButton(next, "primary");
            Action refreshService = details.AddButton(toAvailable, "success");
            refreshButtons = () => { refreshNext(); refreshService(); };

            Panel gap = new() { Dock = DockStyle.Right, Width = 10 };
            Controls.Add(new CardPanel("Bakım Panosu", grid) { Note = "Kartı sürükleyince İHA durumu kaydedilir" });
            Controls.Add(gap);
            Controls.Add(details);
            Resize += (sender, e) => details.Visible = gap.Visible = Width >= 1000;
            Load += (sender, e) => Reload();
            grid.Resize += (sender, e) => FitLanes();
            ApplyTheme(UiTheme.IsDark);
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        private void ConfigureBoard()
        {
            board.OptionsTiles.LayoutMode = TileViewLayoutMode.Kanban;
            board.OptionsTiles.Orientation = Orientation.Horizontal;   // sütunlar yan yana
            board.OptionsTiles.ItemSize = UiKit.Scale(212, 138);
            board.OptionsTiles.GroupTextPadding = new Padding(8, 6, 8, 6);
            board.OptionsBehavior.Editable = true;   // durum alanı sürüklemeyle değişir
            board.OptionsDragDrop.AllowDrag = true;
            board.OptionsTiles.HorizontalContentAlignment = DevExpress.Utils.HorzAlignment.Near;
            board.ColumnSet.GroupColumn = board.Columns[nameof(DroneCard.Lane)];

            foreach (string lane in MaintenanceCodes.Select(LaneOf).Prepend(FleetLane))
                board.OptionsKanban.Groups.Add(new KanbanGroup { GroupValue = lane, Caption = lane });

            CardViews.OnItem<DroneCard>(board, (element, card) =>
            {
                CardViews.SetBattery(element, card.Battery);
                if (element.FindElementById("priority") is { } tag)
                    tag.ClassName = $"badge {card.PriorityKind}";
                // Sol şerit önceliğin rengidir: kırmızı acil, sarı yüksek, mavi normal.
                if (element.FindElementById("strip") is { } strip)
                    strip.ClassName = $"strip strip{card.PriorityKind}";
            });
            board.ItemClick += (sender, e) => Select(board.GetRow(e.Item.RowHandle) as DroneCard);
            board.BeforeItemDrop += (sender, e) =>
            {
                // Kayıt başarısız olursa kart eski sütununda kalır.
                if (!Equals(e.GroupColumnValue, e.NewGroupColumnValue) &&
                    board.GetRow(e.RowHandle) is DroneCard card &&
                    !ChangeStatus(card, CodeOfLane((string)e.NewGroupColumnValue)))
                    e.Handled = true;
            };
            board.ItemDrop += (sender, e) => BeginInvoke(() => Reload(selected?.Id));
        }

        private static string NextStage(DroneCard card) => StatusCode(card.Status) switch
        {
            "Maintenance Planned" => "Maintenance",
            "Maintenance" => "Maintenance Test",
            "Maintenance Test" => "Maintenance Completed",
            "Maintenance Completed" => "Available",
            _ => "Maintenance Planned"
        };

        // Beş sütun pano genişliğine sığdırılır; çok darsa yatay kaydırma açılır.
        private void FitLanes()
        {
            board.OptionsTiles.IndentBetweenGroups = UiKit.Scale(10);
            board.OptionsTiles.Padding = new Padding(UiKit.Scale(6));
            // Sütun başlığı ve iç boşluklar için sütun başına ek pay bırakılır; beş sütun kesilmeden sığar.
            int lane = (grid.ClientSize.Width - UiKit.Scale(40)) / 5 - UiKit.Scale(36) - board.OptionsTiles.ItemPadding.Horizontal;
            board.OptionsTiles.ItemSize = new Size(Math.Max(UiKit.Scale(150), lane), UiKit.Scale(138));
        }

        private static string StatusCode(string text) =>
            DisplayText.DroneStatuses.First(status => status.Value == text).Key;

        private void Reload(int? selectId = null)
        {
            try
            {
                data = new SnapshotService().Load();
                grid.DataSource = data.Drones.Select(drone =>
                {
                    double minutes = data.Flights.Where(f => f.DroneId == drone.Id).Sum(f => f.DurationMinutes);
                    var (priority, kind) = PriorityOf(drone);
                    return new DroneCard
                    {
                        Id = drone.Id, Model = drone.Model, SerialNumber = drone.SerialNumber,
                        Battery = drone.BatteryLevel, Usage = $"{minutes / 60:0.#} sa",
                        Status = DisplayText.Translate(DisplayText.DroneStatuses, drone.Status),
                        Lane = LaneOf(drone.Status), Priority = priority, PriorityKind = kind
                    };
                }).ToList();
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
            // Sütun başlığında kart sayısı; boş sütun "0" ile açıkça görünür.
            foreach (KanbanGroup group in board.OptionsKanban.Groups)
            {
                int count = (grid.DataSource as List<DroneCard>)?.Count(card => card.Lane == (string)group.GroupValue) ?? 0;
                // "Bakımı Tamamlandı" sütunu dar ekranda kesilmesin diye kısa başlıkla gösterilir.
                string caption = (string)group.GroupValue == DisplayText.DroneStatuses["Maintenance Completed"] ? "Tamamlandı" : (string)group.GroupValue;
                group.Caption = $"{caption}  ·  {count}";
            }
            FitLanes();
            board.FocusedRowHandle = GridControl.InvalidRowHandle;
            Select(null);
            if (selectId.HasValue)
                SelectRecord(selectId.Value);
        }

        public void SelectRecord(int id)
        {
            int index = (grid.DataSource as List<DroneCard>)?.FindIndex(card => card.Id == id) ?? -1;
            if (index < 0)
                return;
            board.FocusedRowHandle = board.GetRowHandle(index);
            Select(board.GetRow(board.FocusedRowHandle) as DroneCard);
        }

        private void Select(DroneCard? card)
        {
            selected = card;
            CardViews.ShowSelected(board, card?.Id);
            details.Show(card == null ? null : Describe(card));
            refreshButtons();
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private RecordDetail Describe(DroneCard card)
        {
            var flights = data!.Flights.Where(f => f.DroneId == card.Id).ToList();
            var problems = data.Logs.Where(log => log.Flight?.DroneId == card.Id && log.EventType is "Warning" or "Error")
                .Take(4).Select(LogRow.From).ToList();

            List<(string, string)> fields = new()
            {
                ("Uçuş sayısı", $"{flights.Count}"),
                ("Toplam süre", DisplayText.Duration(flights.Sum(f => f.DurationMinutes))),
                ("Son uçuş", flights.Count == 0 ? "Yok" : $"{flights.Max(f => f.TakeoffTime).ToLocalTime():dd.MM.yyyy HH:mm}"),
                ("Açık görev", $"{OpenMissions(card.Id).Count}")
            };
            fields.AddRange(problems.Select(log => ($"{log.EventType} {log.RecordedAt:dd.MM}", log.Message)));

            return new RecordDetail(card.Model, card.SerialNumber, card.Status, fields)
            {
                Battery = card.Battery,
                Warnings = card.Battery <= OperationalAlerts.LowBattery
                    ? new[] { "Batarya düşük" } : Array.Empty<string>()
            };
        }

        // Öncelik kayıtlardan çıkar: hata günlüğü veya kritik batarya = Acil; açık görevi
        // beklerken bakımda olmak ya da uyarı günlüğü = Yüksek; diğerleri Normal.
        private (string Text, StatusKind Kind) PriorityOf(Drone drone)
        {
            var logs = data!.Logs.Where(log => log.Flight?.DroneId == drone.Id && log.RecordedAt >= DateTime.UtcNow.AddDays(-30)).ToList();
            if (drone.BatteryLevel <= OperationalAlerts.LowBattery || logs.Any(log => log.EventType == "Error"))
                return ("Acil", StatusKind.Critical);
            if ((drone.IsInMaintenance && OpenMissions(drone.Id).Count > 0) || logs.Any(log => log.EventType == "Warning"))
                return ("Yüksek", StatusKind.Warning);
            return ("Normal", StatusKind.Neutral);
        }

        private List<Mission> OpenMissions(int droneId) =>
            data!.Missions.Where(m => m.DroneId == droneId && m.Status is "Planned" or "In Progress").ToList();

        private bool CanMoveTo(string status) =>
            selected != null && UserSessionCanEdit && selected.Status != DisplayText.DroneStatuses[status];

        private static bool UserSessionCanEdit => Security.UserSession.CanEdit(Security.AppArea.Drones);

        private void MoveSelected(string status)
        {
            if (selected is DroneCard card && ChangeStatus(card, status))
                Reload(card.Id);
        }

        private bool ChangeStatus(DroneCard card, string status)
        {
            try
            {
                int open = OpenMissions(card.Id).Count;
                if (status is "Maintenance" or "Maintenance Test" && open > 0 && !UiKit.ConfirmWarning("Açık Görev Var",
                        $"{card.Model} için {open} açık görev var. Görevler değiştirilmez.\nİHA yine de bakıma alınsın mı?"))
                    return false;

                Drone source = data!.Drones.First(drone => drone.Id == card.Id);
                repository.Update(new Drone(source.Model, source.SerialNumber, source.BatteryLevel)
                    { Id = source.Id, Status = status });
                UiKit.Notify($"{card.Model}: {DisplayText.DroneStatuses[status]}");
                UiKit.RaiseDataChanged();
                return true;
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
                return false;
            }
        }

        void IThemeAware.ApplyTheme(bool dark) => ApplyTheme(dark);

        private void ApplyTheme(bool dark)
        {
            BackColor = UiTheme.Workspace;
            grid.BackColor = UiTheme.SurfaceDark;
            CardViews.SetTemplate(board, Body, Styles);
            board.Appearance.Group.BackColor = UiTheme.Workspace;
            board.Appearance.Group.Options.UseBackColor = true;
            board.Appearance.GroupText.Font = AppFonts.Heading(10F);
            board.Appearance.GroupText.ForeColor = UiTheme.TextPrimaryDark;
            board.Appearance.GroupText.Options.UseFont = board.Appearance.GroupText.Options.UseForeColor = true;
        }
    }
}

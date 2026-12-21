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
    // Kanban panosu: kart başka sütuna sürüklenince İHA'nın durumu veritabanında değişir.
    public sealed class MaintenancePage : XtraUserControl, ICommandPage, IRecordPage, IThemeAware
    {
        // Sürükleme sırasında TileView durum alanını değiştirebilmelidir.
        private sealed class DroneCard : IRow
        {
            public int Id { get; init; }
            public string Model { get; init; } = "";
            public string SerialNumber { get; init; } = "";
            public double Battery { get; init; }
            public string Status { get; set; } = "";
            public string Usage { get; init; } = "";
            public string BatteryText => $"Batarya %{Battery:0}";
        }

        private const string Body = """
            <div class='cell'><div class='kanban' id='card'><div class='inner'>
              <div class='title name'>${Model}</div>
              <div class='muted'>${SerialNumber}</div>
              <div class='row between' style='margin-top: 8px;'><div>${BatteryText}</div><div class='muted'>${Usage}</div></div>
              <div class='track' id='battery' style='margin-top: 8px;'></div>
            </div></div></div>
            """;

        private const string Styles = """
            .cell { width: 100%; height: 100%; display: flex; flex-direction: row; }
            .kanban { flex-grow: 1; margin: 1px 3px 3px 1px; display: flex; flex-direction: column; background-color: %raised%; border: 1px solid %border%; border-radius: 10px; font-size: 13px; color: %text%; }
            .inner { padding: 12px 14px; display: flex; flex-direction: column; }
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

            toMaintenance = new("Bakım", "Bakıma Al", AppIcons.Maintenance, () => MoveSelected("Maintenance"))
                { Hint = "Seçili İHA'yı bakıma alır.", CanExecute = () => CanMoveTo("Maintenance") };
            toAvailable = new("Bakım", "Bakımı Bitir", AppIcons.Healthy, () => MoveSelected("Available"))
                { Hint = "Seçili İHA'yı müsait durumuna getirir.", CanExecute = () => CanMoveTo("Available") };
            Commands = new List<PageCommand>
            {
                toMaintenance, toAvailable,
                new("Veri", "Yenile", AppIcons.Refresh, () => Reload())
                    { Hint = "Kayıtları veritabanından yeniden okur." }
            };

            board = CardViews.Create(grid, nameof(DroneCard.Model), nameof(DroneCard.SerialNumber),
                nameof(DroneCard.Battery), nameof(DroneCard.Status), nameof(DroneCard.Usage),
                nameof(DroneCard.BatteryText));
            grid.MainView = board;
            ConfigureBoard();

            Action refreshStart = details.AddButton(toMaintenance, "primary");
            Action refreshEnd = details.AddButton(toAvailable, "success");
            refreshButtons = () => { refreshStart(); refreshEnd(); };

            Panel gap = new() { Dock = DockStyle.Right, Width = 10 };
            Controls.Add(new CardPanel("Bakım Panosu", grid) { Note = "Kartı sürükleyince İHA durumu kaydedilir" });
            Controls.Add(gap);
            Controls.Add(details);
            Resize += (sender, e) => details.Visible = gap.Visible = Width >= 1000;
            Load += (sender, e) => Reload();
            ApplyTheme(UiTheme.IsDark);
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        private void ConfigureBoard()
        {
            board.OptionsTiles.LayoutMode = TileViewLayoutMode.Kanban;
            board.OptionsTiles.Orientation = Orientation.Horizontal;   // sütunlar yan yana
            board.OptionsTiles.ItemSize = UiKit.Scale(212, 108);
            board.OptionsTiles.GroupTextPadding = new Padding(8, 6, 8, 6);
            board.OptionsBehavior.Editable = true;   // durum alanı sürüklemeyle değişir
            board.OptionsDragDrop.AllowDrag = true;
            board.OptionsTiles.HorizontalContentAlignment = DevExpress.Utils.HorzAlignment.Near;
            board.ColumnSet.GroupColumn = board.Columns[nameof(DroneCard.Status)];

            foreach (string status in DisplayText.DroneStatuses.Values)
                board.OptionsKanban.Groups.Add(new KanbanGroup { GroupValue = status, Caption = status });

            CardViews.OnItem<DroneCard>(board, (element, card) => CardViews.SetBattery(element, card.Battery));
            board.ItemClick += (sender, e) => Select(board.GetRow(e.Item.RowHandle) as DroneCard);
            board.BeforeItemDrop += (sender, e) =>
            {
                // Kayıt başarısız olursa kart eski sütununda kalır.
                if (!Equals(e.GroupColumnValue, e.NewGroupColumnValue) &&
                    board.GetRow(e.RowHandle) is DroneCard card &&
                    !ChangeStatus(card, StatusCode((string)e.NewGroupColumnValue)))
                    e.Handled = true;
            };
            board.ItemDrop += (sender, e) => BeginInvoke(() => Reload(selected?.Id));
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
                    return new DroneCard
                    {
                        Id = drone.Id, Model = drone.Model, SerialNumber = drone.SerialNumber,
                        Battery = drone.BatteryLevel, Usage = $"{minutes / 60:0.#} sa uçuş",
                        Status = DisplayText.Translate(DisplayText.DroneStatuses, drone.Status)
                    };
                }).ToList();
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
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

        private List<Mission> OpenMissions(int droneId) =>
            data!.Missions.Where(m => m.DroneId == droneId && m.Status is "Planned" or "In Progress").ToList();

        private bool CanMoveTo(string status) =>
            selected != null && selected.Status != DisplayText.DroneStatuses[status];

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
                if (status == "Maintenance" && open > 0 && !UiKit.ConfirmWarning("Açık Görev Var",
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
            board.Appearance.GroupText.Font = AppFonts.Heading(11F);
            board.Appearance.GroupText.ForeColor = UiTheme.TextPrimaryDark;
            board.Appearance.GroupText.Options.UseFont = board.Appearance.GroupText.Options.UseForeColor = true;
        }
    }
}

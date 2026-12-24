using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Forms
{
    public class FlightForm : CrudForm<Flight, FlightRow>
    {
        private const double WarningDurationMinutes = 24 * 60;

        private readonly ComboBoxEdit drone = UiKit.CreateCombo();
        private readonly ComboBoxEdit mission = UiKit.CreateCombo();
        private readonly ComboBoxEdit pilot = UiKit.CreateCombo();
        private readonly CheckedListBoxControl checklist = new() { CheckOnClick = true };
        private readonly LabelControl checklistNote = new() { AutoSizeMode = LabelAutoSizeMode.Vertical };
        private DataSnapshot? snapshot;
        private IReadOnlyList<Mission> missions = Array.Empty<Mission>();
        private readonly DateEdit takeoff = UiKit.CreateDateTime();
        private readonly DateEdit landing = UiKit.CreateDateTime();
        private readonly MemoEdit notes = new();
        private readonly GridControl trackGrid = new() { Dock = DockStyle.Fill };
        private readonly TileView track;

        public FlightForm() : base(new FlightRepository())
        {
            const string Flight = "Uçuş Bilgileri";
            AddField(Flight, "Görev (onaylı veya devam eden)", mission);
            AddField(Flight, "İHA", drone);
            AddField(Flight, "Pilot", pilot);
            AddField(Flight, "Kalkış Zamanı", takeoff);
            AddField(Flight, "İniş Zamanı (uçuş sürüyorsa boş)", landing);
            AddField(Flight, "Operasyon Notları", notes);

            // Uçuş öncesi kontrol listesi: zorunlu maddelerin hepsi işaretlenmeden yeni uçuş kaydedilmez.
            const string Check = "Uçuş Öncesi Kontrol";
            foreach (PreflightChecklist.Item item in PreflightChecklist.Items)
                checklist.Items.Add(item.Key, item.Text + (item.Mandatory ? "" : " (isteğe bağlı)"));
            checklist.MinimumSize = new Size(0, UiKit.Scale(230));
            checklistNote.Width = UiKit.Scale(280);
            AddField(Check, "Kontrol maddeleri", checklist);
            AddField(Check, "", checklistNote);
            checklist.ItemCheck += (sender, e) => { ShowChecklistNote(); OnInputsChanged(); };
            mission.EditValueChanged += (sender, e) => SuggestCrewFromMission();

            track = FlightTrack.Create(trackGrid);
            trackGrid.MainView = track;
            Build();
            AttachView(track);
        }

        protected override AppArea Area => AppArea.Flights;
        protected override Report ExportReport => new FlightHistoryReport();

        protected override IEnumerable<FilterPill<FlightRow>> Pills => new FilterPill<FlightRow>[]
        {
            new("Bugün", row => row.Takeoff.Date == DateTime.Today),
            new("Son 7 Gün", row => row.Takeoff >= DateTime.Today.AddDays(-6)),
            new("Bu Ay", row => row.Takeoff.Year == DateTime.Today.Year && row.Takeoff.Month == DateTime.Today.Month),
            new("İniş Bekleyen", row => row.Landing == null, StatusKind.Info)
        };

        protected override IEnumerable<ColumnSpec> ColumnSpecs => new ColumnSpec[]
        {
            new(nameof(FlightRow.Number), "Uçuş No"), new(nameof(FlightRow.Drone), "İHA"),
            new(nameof(FlightRow.Pilot), "Pilot"),
            new(nameof(FlightRow.Mission), "Görev"), new(nameof(FlightRow.Takeoff), "Kalkış", true),
            new(nameof(FlightRow.Landing), "İniş", true), new(nameof(FlightRow.Minutes), "Süre"),
            new(nameof(FlightRow.State), "Durum"), new(nameof(FlightRow.Notes), "Notlar")
        };

        // Üstte uçuşların zaman şeridi, altta tablo.
        protected override Control BuildWorkspace(Control list)
        {
            CardPanel trackCard = new("Uçuş Zaman Şeridi", trackGrid, padding: 8)
                { Dock = DockStyle.Top, Height = UiKit.Scale(206), Note = "En yeni uçuş solda · süreler kayıtlardan" };
            Panel gap = new() { Dock = DockStyle.Top, Height = 10 };
            Panel workspace = new() { Dock = DockStyle.Fill };
            workspace.Controls.Add(list);
            workspace.Controls.Add(gap);
            workspace.Controls.Add(trackCard);
            workspace.Resize += (sender, e) => trackCard.Visible = gap.Visible = workspace.Height >= UiKit.Scale(500);
            return workspace;
        }

        protected override void OnThemeChanged() => FlightTrack.ApplyTheme(track);

        // Süre tabloda "1 sa 52 dk" olarak görünür; sıralama ve dışa aktarma dakika değeriyle yapılır.
        private bool durationFormatted;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (durationFormatted)
                return;
            durationFormatted = true;
            View.Columns[nameof(FlightRow.Minutes)].MinWidth = UiKit.Scale(96);
            View.CustomColumnDisplayText += (sender, args) =>
            {
                if (args.Column.FieldName == nameof(FlightRow.Minutes) && args.Value is double minutes)
                    args.DisplayText = View.GetListSourceRowCellValue(args.ListSourceRowIndex, nameof(FlightRow.Landing)) == null
                        ? "sürüyor" : DisplayText.ShortDuration(minutes);
            };
        }

        protected override EntityText Info => new("Uçuş",
            "İHA, pilot, kalkış zamanı ve uçuş öncesi kontrol listesi zorunludur. Uçuş sürüyorsa iniş alanını boş bırakın.\n\n" +
            "Bakımdaki/elverişsiz İHA ile, çakışan saatlerde veya görev penceresi dışında uçuş kaydedilemez. Süre kayıt sırasında hesaplanır.",
            AppIcons.Flight, "Ayrıntıları görmek için tablodan bir uçuş seçin.");

        protected override FilterSpec? Filter => new("İniş durumu", nameof(FlightRow.State),
            new[] { FlightRow.Landed, FlightRow.InAir }, nameof(FlightRow.Takeoff));

        protected override RecordDetail Describe(Flight flight)
        {
            FlightRow row = FlightRow.From(flight);
            return new(row.Number, row.Drone, row.State, new[]
            {
                ("Görev", row.Mission),
                ("Pilot", row.Pilot),
                ("Kontrol listesi", row.Checklist + (flight.PreflightCompletedAt is DateTime done ? $" · {done.ToLocalTime():dd.MM.yyyy HH:mm}" : "")),
                ("Günlük kaydı", snapshot == null ? "-" : $"{snapshot.Logs.Count(l => l.FlightId == flight.Id)} kayıt" +
                    (snapshot.Logs.Any(l => l.FlightId == flight.Id && l.HasPosition) ? " · konum içeriyor" : "")),
                ("Kalkış", $"{row.Takeoff:dd.MM.yyyy HH:mm}"),
                ("İniş", row.Landing?.ToString("dd.MM.yyyy HH:mm") ?? "Girilmedi"),
                ("Süre", row.Landing == null ? "İnişten sonra hesaplanır" : DisplayText.Duration(row.Minutes)),
                ("Notlar", row.Notes)
            });
        }

        protected override FlightRow ToRow(Flight entity) => FlightRow.From(entity);

        private List<CrewMember> pilots = new();

        protected override void PrepareChoices()
        {
            snapshot = new SnapshotService().Load();
            pilots = new CrewService().Pilots(includeInactive: true);
        }

        protected override void LoadChoices()
        {
            if (snapshot == null)
                return;
            missions = snapshot.Missions;
            UiKit.Fill(drone, snapshot.Drones
                .Select(d => new Choice<int>(d.Id, d.DisplayName + (snapshot.ReadinessOf(d).CanFly ? "" : " · uçuşa uygun değil"))));

            // Kapalı görevler listede görünür (eski uçuşlar için) ama yeni uçuş yalnızca açık göreve bağlanır.
            UiKit.Fill(mission, missions
                .Select(m => new Choice<int?>(m.Id, $"{m.Name} · {DisplayText.Translate(DisplayText.MissionStatuses, m.Status)}"))
                .Prepend(new Choice<int?>(null, "(Göreve bağlı olmayan uçuş: test / eğitim)")));
            UiKit.Fill(pilot, pilots
                .Select(p => new Choice<int?>(p.Id, p.Label))
                .Prepend(new Choice<int?>(null, "(Seçilmedi)")));
        }

        // Görev seçilince görevin İHA'sı ve pilotu önerilir (kullanıcı pilotu değiştirebilir).
        private void SuggestCrewFromMission()
        {
            if (Selected != null || UiKit.Selected<int?>(mission) is not int id || missions.FirstOrDefault(m => m.Id == id) is not Mission chosen)
                return;
            if (chosen.DroneId is int droneId)
                UiKit.Select(drone, droneId);
            if (chosen.PilotId is int pilotId && UiKit.Selected<int?>(pilot) == null)
                UiKit.Select<int?>(pilot, pilotId);
        }

        private IEnumerable<string> CheckedKeys() =>
            checklist.Items.Where(item => item.CheckState == CheckState.Checked).Select(item => (string)item.Value);

        private void ShowChecklistNote()
        {
            if (Selected != null)
            {
                checklistNote.Text = Selected.PreflightCompletedAt.HasValue
                    ? "Bu uçuşun kontrol listesi kayıt sırasında onaylandı; sonradan değiştirilemez."
                    : "Bu uçuş kontrol listesi özelliğinden önce kaydedildi.";
                return;
            }
            int missing = PreflightChecklist.Missing(PreflightChecklist.Join(CheckedKeys())).Count();
            checklistNote.Text = missing == 0
                ? "Zorunlu maddelerin hepsi onaylandı."
                : $"{missing} zorunlu madde onaylanmadı. Uçuş kaydedilemez.";
        }

        protected override void OnInputsChanged()
        {
            if (Selected != null)
                return;
            int missing = PreflightChecklist.Missing(PreflightChecklist.Join(CheckedKeys())).Count();
            Drone? chosen = snapshot?.Drones.FirstOrDefault(d => d.Id == UiKit.Selected<int>(drone));
            Readiness? readiness = chosen == null ? null : snapshot!.ReadinessOf(chosen);
            if (readiness is { CanFly: false })
                Editor.SetNotice($"İHA uçuşa uygun değil: {readiness.Reason}", StatusKind.Critical);
            else if (UiKit.Selected<int?>(pilot) == null)
                Editor.SetNotice("Pilot seçin.", StatusKind.Neutral);
            else if (missing > 0)
                Editor.SetNotice($"Uçuş öncesi kontrol listesinde {missing} zorunlu madde eksik (Uçuş Öncesi Kontrol sekmesi).", StatusKind.Warning);
            else if (readiness is { Warnings.Count: > 0 })
                Editor.SetNotice("Uyarı: " + string.Join(" ", readiness.Warnings), StatusKind.Warning);
            else
                Editor.SetNotice("Uçuş kaydı için gerekli bilgiler tamam.", StatusKind.Good);
        }

        protected override Flight ReadInputs()
        {
            DateTime start = UiKit.ReadDate(takeoff)
                ?? throw new InputValidationException("Lütfen kalkış tarihini girin.");
            DateTime? finish = UiKit.ReadDate(landing);

            Flight flight = new()
            {
                DroneId = UiKit.Selected<int>(drone),
                MissionId = UiKit.Selected<int?>(mission),
                PilotId = UiKit.Selected<int?>(pilot),
                TakeoffTime = ToUtc(start),
                LandingTime = finish.HasValue ? ToUtc(finish.Value) : null,
                Notes = notes.Text.Trim(),
                PreflightChecks = Selected?.PreflightChecks ?? PreflightChecklist.Join(CheckedKeys())
            };
            flight.CalculateDuration();
            return flight;
        }

        protected override bool ConfirmSave(Flight flight) =>
            flight.DurationMinutes < WarningDurationMinutes ||
            UiKit.ConfirmWarning(
                "Uzun Süre Uyarısı",
                $"Uçuş süresi 24 saat veya daha uzun ({DisplayText.Duration(flight.DurationMinutes)}).\n" +
                "Tarihler doğru mu?");

        protected override string DeleteQuestion(Flight flight) =>
            $"{base.DeleteQuestion(flight)}\n\nGünlük kaydı olan uçuş silinmez (uçuş geçmişi korunur).";

        protected override void ShowInputs(Flight flight)
        {
            UiKit.Select(drone, flight.DroneId);
            UiKit.Select(mission, flight.MissionId);
            UiKit.Select(pilot, flight.PilotId);
            IReadOnlyList<string> done = PreflightChecklist.Parse(flight.PreflightChecks);
            foreach (DevExpress.XtraEditors.Controls.CheckedListBoxItem item in checklist.Items)
                item.CheckState = done.Contains((string)item.Value) ? CheckState.Checked : CheckState.Unchecked;
            checklist.Enabled = false;
            ShowChecklistNote();
            takeoff.EditValue = flight.TakeoffTime.ToLocalTime();
            landing.EditValue = flight.LandingTime?.ToLocalTime();
            notes.Text = flight.Notes;
        }

        protected override void ClearInputs()
        {
            drone.SelectedIndex = -1;
            UiKit.Select<int?>(mission, null);
            UiKit.Select<int?>(pilot, null);
            foreach (DevExpress.XtraEditors.Controls.CheckedListBoxItem item in checklist.Items)
                item.CheckState = CheckState.Unchecked;
            checklist.Enabled = CanEdit;
            ShowChecklistNote();
            takeoff.EditValue = null;
            landing.EditValue = null;
            notes.Text = "";
        }

        // PostgreSQL "timestamp with time zone" alanı UTC bekler.
        private static DateTime ToUtc(DateTime local) =>
            DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
    }
}

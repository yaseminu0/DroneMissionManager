using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Forms
{
    // Bakım kayıtları: arıza/iş tanımı, yapılan iş, değişen parçalar, teknisyen ve uçuşa
    // elverişlilik onayı. Kayıt durumu İHA durumunu belirler (kural kayıt katmanındadır).
    public class MaintenanceRecordForm : CrudForm<MaintenanceRecord, MaintenanceRow>
    {
        private const string Work = "Bakım İşi";
        private const string CloseGroup = "Kapanış ve Sonraki Bakım";

        private readonly ComboBoxEdit drone = UiKit.CreateCombo();
        private readonly ComboBoxEdit type = UiKit.CreateCombo(DisplayText.MaintenanceTypes);
        private readonly ComboBoxEdit status = UiKit.CreateCombo(DisplayText.MaintenanceStatuses);
        private readonly ComboBoxEdit technician = UiKit.CreateCombo();
        private readonly DateEdit opened = UiKit.CreateDateTime();
        private readonly MemoEdit problem = new();
        private readonly MemoEdit work = new();
        private readonly TextEdit parts = new();
        private readonly DateEdit nextDate = UiKit.CreateDateTime();
        private readonly TextEdit nextHours = new();
        private readonly CheckEdit airworthy = new() { Text = "İHA'yı kontrol ettim: uçuşa elverişlidir" };
        private DataSnapshot? snapshot;

        public MaintenanceRecordForm() : base(new MaintenanceRepository())
        {
            problem.Properties.NullValuePrompt = "Örn. 3 numaralı motorda titreşim, periyodik 50 saat bakımı";
            parts.Properties.NullValuePrompt = "Örn. Motor #3, pervane seti";
            nextHours.Properties.NullValuePrompt = "Toplam uçuş saati eşiği (örn. 50)";
            nextDate.Properties.Mask.EditMask = "dd.MM.yyyy";
            nextDate.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";

            AddField(Work, "İHA", drone);
            AddField(Work, "Bakım Türü", type);
            AddField(Work, "Durum", status);
            AddField(Work, "Teknisyen", technician);
            AddField(Work, "Açılış Zamanı", opened);
            AddField(Work, "Arıza / Bakım Nedeni", problem);
            AddField(CloseGroup, "Yapılan İş", work);
            AddField(CloseGroup, "Değişen Parçalar", parts);
            AddField(CloseGroup, "Uçuşa Elverişlilik", airworthy);
            AddField(CloseGroup, "Sonraki Bakım Tarihi", nextDate);
            AddField(CloseGroup, "Sonraki Bakım (toplam uçuş saati)", nextHours);
            Build();
        }

        protected override AppArea Area => AppArea.Maintenance;
        protected override Report ExportReport => new MaintenanceReport();
        protected override string DeleteHint => "Açık (tamamlanmamış) bakım kaydını siler. Tamamlanan kayıtlar geçmiş olarak korunur.";

        protected override EntityText Info => new("Bakım Kaydı",
            "Açık kayıt İHA'yı 'Bakımda', test aşaması 'Test Aşamasında' yapar. Kayıt yalnızca yapılan iş yazılıp uçuşa " +
            "elverişlilik onaylanınca kapanır; İHA bu durumda 'Bakımı Tamamlandı' olur ve Bakım Panosu'ndan hizmete alınır.",
            AppIcons.Maintenance, "Ayrıntıları görmek için bir bakım kaydı seçin.");

        protected override IEnumerable<FilterPill<MaintenanceRow>> Pills => new FilterPill<MaintenanceRow>[]
        {
            new("Açık", row => row.Status != DisplayText.MaintenanceStatuses["Completed"], StatusKind.Warning),
            new("Test", row => row.Status == DisplayText.MaintenanceStatuses["Testing"], StatusKind.Info),
            new("Tamamlanan", row => row.Status == DisplayText.MaintenanceStatuses["Completed"], StatusKind.Good)
        };

        protected override FilterSpec? Filter => new("Durum", nameof(MaintenanceRow.Status),
            DisplayText.MaintenanceStatuses.Values, nameof(MaintenanceRow.Opened));

        protected override IEnumerable<ColumnSpec> ColumnSpecs => Columns.Maintenance;
        protected override MaintenanceRow ToRow(MaintenanceRecord entity) => MaintenanceRow.From(entity);

        protected override RecordDetail Describe(MaintenanceRecord record)
        {
            MaintenanceRow row = MaintenanceRow.From(record);
            Drone? d = snapshot?.Drones.FirstOrDefault(x => x.Id == record.DroneId);
            return new($"Bakım #{row.Id}", row.Drone, row.Status, new[]
            {
                ("Tür", row.Type), ("Teknisyen", row.Technician),
                ("Açılış", $"{row.Opened:dd.MM.yyyy HH:mm}"),
                ("Bitiş", row.Completed?.ToString("dd.MM.yyyy HH:mm") ?? "Devam ediyor"),
                ("Neden", row.Problem), ("Yapılan iş", row.Work.Length > 0 ? row.Work : "-"),
                ("Değişen parçalar", row.Parts.Length > 0 ? row.Parts : "-"),
                ("Elverişlilik", row.Airworthy),
                ("Sonraki bakım", string.Join(" / ", new[] { record.NextDueDate?.ToString("dd.MM.yyyy"), record.NextDueFlightHours is double h ? $"{h:0.#} uçuş saati" : null }.Where(s => s != null).DefaultIfEmpty("Belirlenmedi"))),
                ("İHA uçuş saati", d == null || snapshot == null ? "-" : $"{snapshot.FlightHours(d.Id):0.0} sa"),
                ("İHA durumu", d == null ? "-" : DisplayText.Translate(DisplayText.DroneStatuses, d.Status))
            });
        }

        private List<CrewMember> technicians = new();

        protected override void PrepareChoices()
        {
            snapshot = new SnapshotService().Load();
            technicians = new CrewService().Technicians(includeInactive: true);
        }

        protected override void LoadChoices()
        {
            if (snapshot == null)
                return;
            UiKit.Fill(drone, snapshot.Drones.Select(d =>
                new Choice<int>(d.Id, $"{d.DisplayName} · {DisplayText.Translate(DisplayText.DroneStatuses, d.Status)} · {snapshot.FlightHours(d.Id):0.0} sa")));
            UiKit.Fill(technician, technicians
                .Select(t => new Choice<int?>(t.Id, t.Label))
                .Prepend(new Choice<int?>(null, "(Kaydeden kişi)")));
        }

        protected override void OnInputsChanged()
        {
            if (Selected is { Status: "Completed" })
            {
                Editor.SetNotice("Tamamlanan bakım kaydı değiştirilemez; geçmiş olarak korunur.", StatusKind.Neutral);
                return;
            }
            bool closing = UiKit.Selected<string>(status) == "Completed";
            if (closing && (work.Text.Trim().Length == 0 || !airworthy.Checked))
                Editor.SetNotice("Kapatmak için yapılan işi yazın ve uçuşa elverişlilik onayını işaretleyin.", StatusKind.Warning);
            else if (closing)
                Editor.SetNotice("Kayıt kapanınca İHA 'Bakımı Tamamlandı' olur; hizmete alma Bakım Panosu'ndan yapılır.", StatusKind.Good);
            else
                Editor.SetNotice("Açık bakım kaydı varken İHA uçuşa çıkarılamaz.", StatusKind.Info);
        }

        protected override MaintenanceRecord ReadInputs()
        {
            string hoursText = nextHours.Text.Trim().Replace(',', '.');
            double? hours = hoursText.Length == 0 ? null
                : double.TryParse(hoursText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double h)
                    ? h : throw new InputValidationException("Sonraki bakım saati sayı olmalıdır.");
            DateTime openedAt = UiKit.ReadDate(opened) ?? DateTime.Now;
            return new MaintenanceRecord
            {
                DroneId = UiKit.Selected<int>(drone),
                MaintenanceType = UiKit.Selected<string>(type) ?? "",
                Status = UiKit.Selected<string>(status) ?? "",
                TechnicianId = UiKit.Selected<int?>(technician),
                OpenedAt = DateTime.SpecifyKind(openedAt, DateTimeKind.Local).ToUniversalTime(),
                CompletedAt = Selected?.CompletedAt,
                Problem = problem.Text.Trim(),
                WorkPerformed = work.Text.Trim(),
                ReplacedParts = parts.Text.Trim(),
                Airworthy = airworthy.Checked,
                NextDueDate = UiKit.ReadDate(nextDate)?.Date,
                NextDueFlightHours = hours
            };
        }

        protected override void ShowInputs(MaintenanceRecord record)
        {
            UiKit.Select(drone, record.DroneId);
            UiKit.Select(type, record.MaintenanceType);
            UiKit.Select(status, record.Status);
            UiKit.Select(technician, record.TechnicianId);
            opened.EditValue = record.OpenedAt.ToLocalTime();
            problem.Text = record.Problem;
            work.Text = record.WorkPerformed;
            parts.Text = record.ReplacedParts;
            airworthy.Checked = record.Airworthy;
            nextDate.EditValue = record.NextDueDate;
            nextHours.Text = record.NextDueFlightHours?.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) ?? "";
        }

        protected override void ClearInputs()
        {
            drone.SelectedIndex = -1;
            UiKit.Select(type, "Scheduled");
            UiKit.Select(status, "Open");
            UiKit.Select<int?>(technician, null);
            opened.EditValue = DateTime.Now;
            problem.Text = work.Text = parts.Text = nextHours.Text = "";
            airworthy.Checked = false;
            nextDate.EditValue = null;
        }

        // Bakım Panosu'ndaki "Bakıma Al" gibi kısayollar için: İHA seçili yeni kayıt.
        public void StartFor(int droneId)
        {
            StartNewRecord();
            UiKit.Select(drone, droneId);
        }
    }
}

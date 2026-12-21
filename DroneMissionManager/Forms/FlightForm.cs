using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    public class FlightForm : CrudForm<Flight, FlightRow>
    {
        private const double WarningDurationMinutes = 24 * 60;

        private readonly ComboBoxEdit drone = UiKit.CreateCombo();
        private readonly ComboBoxEdit mission = UiKit.CreateCombo();
        private readonly DateEdit takeoff = UiKit.CreateDateTime();
        private readonly DateEdit landing = UiKit.CreateDateTime();
        private readonly MemoEdit notes = new();

        public FlightForm() : base(new FlightRepository())
        {
            AddField("İHA", drone);
            AddField("Görev", mission);
            AddField("Kalkış", takeoff);
            AddField("İniş", landing);
            AddField("Notlar", notes);
            Build();
        }

        protected override EntityText Info => new("Uçuş",
            "İHA ve kalkış zamanı zorunludur. Uçuş sürüyorsa iniş alanını boş bırakın.\n\n" +
            "Süre, kalkış ve iniş zamanlarından hesaplanır.",
            AppIcons.Flight, "Ayrıntıları görmek için tablodan bir uçuş seçin.");

        protected override int EditorHeight => 560;

        protected override FilterSpec? Filter => new("İniş durumu", nameof(FlightRow.State),
            new[] { FlightRow.Landed, FlightRow.InAir }, nameof(FlightRow.Takeoff));

        protected override RecordDetail Describe(Flight flight)
        {
            FlightRow row = FlightRow.From(flight);
            return new($"Uçuş #{row.Id}", row.Drone, "", new[]
            {
                ("İniş durumu", row.State), ("Görev", row.Mission),
                ("Kalkış", $"{row.Takeoff:dd.MM.yyyy HH:mm}"),
                ("İniş", row.Landing?.ToString("dd.MM.yyyy HH:mm") ?? "Girilmedi"),
                ("Süre", row.Landing == null ? "İnişten sonra hesaplanır" : DisplayText.Duration(row.Minutes)),
                ("Notlar", row.Notes)
            });
        }

        protected override IEnumerable<ColumnSpec> ColumnSpecs => Columns.Flights;
        protected override FlightRow ToRow(Flight entity) => FlightRow.From(entity);

        protected override void LoadChoices()
        {
            UiKit.Fill(drone, new DroneRepository().GetAll()
                .Select(d => new Choice<int>(d.Id, d.DisplayName)));

            UiKit.Fill(mission, new MissionRepository().GetAll()
                .Select(m => new Choice<int?>(m.Id, m.Name))
                .Prepend(new Choice<int?>(null, "(Göreve atanmamış)")));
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
                TakeoffTime = ToUtc(start),
                LandingTime = finish.HasValue ? ToUtc(finish.Value) : null,
                Notes = notes.Text.Trim()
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

        protected override string DeleteQuestion(Flight flight)
        {
            int logs = new FlightRepository().CountLogs(flight.Id);
            string question = base.DeleteQuestion(flight);

            return logs == 0
                ? question
                : $"{question}\n\nDİKKAT: Bu uçuşa bağlı {logs} günlük kaydı da kalıcı olarak silinecek.";
        }

        protected override void ShowInputs(Flight flight)
        {
            UiKit.Select(drone, flight.DroneId);
            UiKit.Select(mission, flight.MissionId);
            takeoff.EditValue = flight.TakeoffTime.ToLocalTime();
            landing.EditValue = flight.LandingTime?.ToLocalTime();
            notes.Text = flight.Notes;
        }

        protected override void ClearInputs()
        {
            drone.SelectedIndex = -1;
            UiKit.Select<int?>(mission, null);
            takeoff.EditValue = null;
            landing.EditValue = null;
            notes.Text = "";
        }

        // PostgreSQL "timestamp with time zone" alanı UTC bekler.
        private static DateTime ToUtc(DateTime local) =>
            DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
    }
}

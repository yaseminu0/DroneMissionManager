using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    // Uçuş günlükleri: zaman çizelgesi ve tablo aynı kayıtların iki görünümüdür.
    public class FlightLogForm : CrudForm<FlightLog, LogRow>
    {
        private readonly ComboBoxEdit flight = UiKit.CreateCombo();
        private readonly ComboBoxEdit eventType = UiKit.CreateCombo(DisplayText.EventTypes);
        private readonly DateEdit recordedAt = UiKit.CreateDateTime();
        private readonly MemoEdit message = new();
        private readonly TileView timeline;

        public FlightLogForm() : base(new FlightLogRepository())
        {
            AddField("Uçuş", flight);
            AddField("Olay Türü", eventType);
            AddField("Kayıt Tarihi", recordedAt);
            AddField("Açıklama", message);

            AddCommand(new("Görünüm", "Zaman Çizelgesi", AppIcons.Timeline, () => ShowView(chronological: true))
                { Hint = "Olayları oluş sırasıyla gösterir." });
            AddCommand(new("Görünüm", "Tablo", AppIcons.Table, () => ShowView(chronological: false))
                { Hint = "Olayları sıralanabilir ve aranabilir tablo olarak gösterir." });
            Build();

            timeline = LogCards.CreateTimeline(Grid);
            timeline.ItemClick += (sender, e) => SelectRow(timeline.GetRow(e.Item.RowHandle));
            timeline.ItemDoubleClick += (sender, e) => OpenEditor(isNew: false);
            AttachView(timeline);
            Grid.MainView = timeline;
        }

        protected override EntityText Info => new("Günlük Kaydı",
            "Uçuş, olay türü ve açıklama zorunludur.\n\nKayıtlar elle girilir; İHA'dan otomatik okunmaz.",
            AppIcons.FlightLog, "Ayrıntıları görmek için bir olaya tıklayın.");

        protected override FilterSpec? Filter => new("Olay türü", nameof(LogRow.EventType),
            DisplayText.EventTypes.Values, nameof(LogRow.RecordedAt));

        protected override RecordDetail Describe(FlightLog log)
        {
            LogRow row = LogRow.From(log);
            return new(row.Message, $"Uçuş #{row.FlightId}", row.EventType, new[]
            {
                ("Tarih", $"{row.RecordedAt:dd.MM.yyyy HH:mm}"), ("İHA", row.Drone), ("Kayıt No", $"{row.Id}")
            });
        }

        protected override void OnThemeChanged() => LogCards.ApplyTheme(timeline);

        private void ShowView(bool chronological)
        {
            Grid.MainView = chronological ? timeline : View;
            ClearSelection();
        }

        protected override IEnumerable<ColumnSpec> ColumnSpecs => Columns.Logs;
        protected override LogRow ToRow(FlightLog entity) => LogRow.From(entity);

        protected override void LoadChoices() =>
            UiKit.Fill(flight, new FlightRepository().GetAll()
                .OrderByDescending(f => f.Id)
                .Select(f => new Choice<int>(f.Id, f.DisplayName)));

        protected override FlightLog ReadInputs() => new()
        {
            FlightId = UiKit.Selected<int>(flight),
            EventType = UiKit.Selected<string>(eventType) ?? "",
            Message = message.Text.Trim(),
            RecordedAt = DateTime.SpecifyKind(
                UiKit.ReadDate(recordedAt) ?? DateTime.Now, DateTimeKind.Local).ToUniversalTime()
        };

        protected override void ShowInputs(FlightLog log)
        {
            UiKit.Select(flight, log.FlightId);
            UiKit.Select(eventType, log.EventType);
            recordedAt.EditValue = log.RecordedAt.ToLocalTime();
            message.Text = log.Message;
        }

        protected override void ClearInputs()
        {
            flight.SelectedIndex = -1;
            eventType.SelectedIndex = -1;
            recordedAt.EditValue = DateTime.Now;
            message.Text = "";
        }
    }
}

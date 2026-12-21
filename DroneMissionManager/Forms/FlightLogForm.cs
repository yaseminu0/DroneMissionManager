using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    public class FlightLogForm : CrudForm<FlightLog, LogRow>
    {
        private readonly ComboBoxEdit flight = UiKit.CreateCombo();
        private readonly ComboBoxEdit eventType = UiKit.CreateCombo(DisplayText.EventTypes);
        private readonly DateEdit recordedAt = UiKit.CreateDateTime();
        private readonly MemoEdit message = new();

        public FlightLogForm() : base(new FlightLogRepository())
        {
            AddField("Uçuş", flight);
            AddField("Olay Türü", eventType);
            AddField("Kayıt Tarihi", recordedAt);
            AddField("Açıklama", message);
            Build();
            View.RowStyle += HighlightRow;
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

        // Uyarı ve hata satırları renklendirilir.
        private void HighlightRow(object sender, RowStyleEventArgs e)
        {
            if (e.RowHandle < 0 || View.GetRow(e.RowHandle) is not LogRow row)
                return;

            if (row.EventType == DisplayText.EventTypes["Warning"])
                e.Appearance.BackColor = Color.FromArgb(112, 78, 20);
            else if (row.EventType == DisplayText.EventTypes["Information"])
                e.Appearance.BackColor = UiTheme.SurfaceDark;
            else if (row.EventType == DisplayText.EventTypes["Error"])
                e.Appearance.BackColor = Color.FromArgb(118, 54, 54);
            e.Appearance.ForeColor = UiTheme.TextPrimaryDark;
        }
    }
}

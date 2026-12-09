using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    public class MissionForm : CrudForm<Mission, MissionRow>
    {
        private readonly TextEdit name = new();
        private readonly TextEdit location = new();
        private readonly MemoEdit description = new();
        private readonly DateEdit start = UiKit.CreateDateTime();
        private readonly DateEdit end = UiKit.CreateDateTime();
        private readonly ComboBoxEdit status = UiKit.CreateCombo(DisplayText.MissionStatuses);
        private readonly ComboBoxEdit drone = UiKit.CreateCombo();

        public MissionForm() : base(new MissionRepository())
        {
            AddField("Görev Adı", name);
            AddField("Konum", location);
            AddField("Açıklama", description);
            AddField("Başlangıç", start);
            AddField("Bitiş", end);
            AddField("Durum", status);
            AddField("İHA", drone);
            Build();
        }

        protected override IEnumerable<ColumnSpec> ColumnSpecs => Columns.Missions;
        protected override MissionRow ToRow(Mission entity) => MissionRow.From(entity);

        protected override void LoadChoices() =>
            UiKit.Fill(drone, new DroneRepository().GetAll()
                .Select(d => new Choice<int?>(d.Id, d.DisplayName))
                .Prepend(new Choice<int?>(null, "(Atanmadı)")));

        protected override Mission ReadInputs() => new()
        {
            Name = name.Text.Trim(),
            Location = location.Text.Trim(),
            Description = description.Text.Trim(),
            PlannedStartDate = UiKit.ReadDate(start)
                ?? throw new InputValidationException("Başlangıç tarihini seçin."),
            PlannedEndDate = UiKit.ReadDate(end)
                ?? throw new InputValidationException("Bitiş tarihini seçin."),
            Status = UiKit.Selected<string>(status) ?? "",
            DroneId = UiKit.Selected<int?>(drone)
        };

        protected override void ShowInputs(Mission mission)
        {
            name.Text = mission.Name;
            location.Text = mission.Location;
            description.Text = mission.Description;
            start.EditValue = mission.PlannedStartDate;
            end.EditValue = mission.PlannedEndDate;
            UiKit.Select(status, mission.Status);
            UiKit.Select(drone, mission.DroneId);
        }

        protected override void ClearInputs()
        {
            name.Text = "";
            location.Text = "";
            description.Text = "";
            start.EditValue = DateTime.Today;
            end.EditValue = DateTime.Today.AddDays(1);
            UiKit.Select(status, "Planned");
            UiKit.Select<int?>(drone, null);
        }
    }
}

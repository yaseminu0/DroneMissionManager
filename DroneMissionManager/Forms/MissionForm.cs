using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Pages;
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
        private readonly TacticalMap map = new();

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

        protected override EntityText Info => new("Görev",
            "Ad, konum ve tarihler zorunludur.\n\nKonumda il adı geçerse (ör. \"Ankara / Çankaya\") " +
            "görev haritada o ilin merkezinde gösterilir.",
            AppIcons.Mission, "Ayrıntıları ve uyarıları görmek için bir görev seçin.");

        protected override int EditorHeight => 780;

        protected override FilterSpec? Filter => new("Durum", nameof(MissionRow.Status),
            DisplayText.MissionStatuses.Values, nameof(MissionRow.Start));

        // Üstte harita, altta görev listesi; aradaki çizgi sürüklenebilir.
        protected override Control BuildWorkspace(Control list)
        {
            SplitContainerControl split = new()
            {
                Dock = DockStyle.Fill, Horizontal = false, FixedPanel = SplitFixedPanel.None
            };
            split.Panel1.Controls.Add(new CardPanel("Görev Haritası", map) { Note = TacticalMap.Explanation });
            split.Panel2.Controls.Add(list);
            split.Panel1.MinSize = 120;
            split.Panel2.MinSize = 180;
            split.SizeChanged += (sender, e) =>
            {
                // Pencere kısaysa liste harita yerine öne alınır.
                bool showMap = split.Height >= UiKit.Scale(360);
                split.PanelVisibility = showMap ? SplitPanelVisibility.Both : SplitPanelVisibility.Panel2;
                if (showMap)
                    split.SplitterPosition = (int)(split.Height * 0.46);
            };
            return split;
        }

        protected override void OnEntitiesLoaded() => map.ShowMissions(Entities);
        protected override void OnSelected(Mission? mission) => map.Highlight(mission);

        protected override RecordDetail Describe(Mission mission)
        {
            MissionRow row = MissionRow.From(mission);
            return new(row.Name, row.Location, row.Status, new[]
            {
                ("İHA", row.Drone), ("Başlangıç", $"{row.Start:dd.MM.yyyy HH:mm}"),
                ("Bitiş", $"{row.End:dd.MM.yyyy HH:mm}"),
                ("Haritadaki il", ProvinceCatalog.Find(row.Location)?.Name ?? "Belirlenemedi"),
                ("Açıklama", row.Description)
            })
            {
                Warnings = OperationalAlerts.MissionWarnings(mission, Entities, DateTime.Now).ToList()
            };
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

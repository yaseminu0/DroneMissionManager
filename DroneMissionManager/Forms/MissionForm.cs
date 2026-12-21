using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Pages;
using DroneMissionManager.Repositories;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Reports;

namespace DroneMissionManager.Forms
{
    // Görev planlama: harita ve etkin görev özeti üstte, liste altta, form sağda.
    public class MissionForm : CrudForm<Mission, MissionRow>
    {
        private const string General = "Genel Bilgiler";
        private const string Schedule = "Zaman ve İHA";

        private readonly TextEdit name = new();
        private readonly ComboBoxEdit location = new();
        private readonly ComboBoxEdit origin = new();
        private readonly MemoEdit description = new();
        private readonly DateEdit start = UiKit.CreateDateTime();
        private readonly DateEdit end = UiKit.CreateDateTime();
        private readonly ComboBoxEdit status = UiKit.CreateCombo(DisplayText.MissionStatuses);
        private readonly ComboBoxEdit drone = UiKit.CreateCombo();
        private readonly MissionMap map = new();
        private readonly HtmlView summary = new();
        private IReadOnlyList<Drone> drones = Array.Empty<Drone>();

        public MissionForm() : base(new MissionRepository())
        {
            name.Properties.NullValuePrompt = "Örn. Keban Barajı kıyı denetimi";
            // Konum: il / ilçe / mahalle veya önemli yer. Kalkış noktası yazılırsa harita
            // kalkıştan hedefe planlanan rotayı çizer (canlı GPS değildir). İkisi tek alanda
            // "Kalkış → Hedef" olarak saklanır; veritabanı şeması değişmez.
            string[] places = ProvinceCatalog.Suggestions.ToArray();
            foreach (ComboBoxEdit edit in new[] { location, origin })
            {
                edit.Properties.TextEditStyle = TextEditStyles.Standard;   // serbest metin de yazılabilir
                edit.Properties.Items.AddRange(places);
                edit.Properties.DropDownRows = 14;
                edit.Properties.AutoComplete = true;
            }
            location.Properties.NullValuePrompt = "Örn. Elazığ / Merkez / Harput Kalesi";
            origin.Properties.NullValuePrompt = "Boş bırakılabilir · örn. Elazığ / Merkez";

            AddField(General, "Görev Adı", name);
            AddField(General, "Hedef Konum (il / ilçe / mahalle)", location);
            AddField(General, "Kalkış Noktası (isteğe bağlı · rota için)", origin);
            AddField(General, "Görev Talimatı ve Açıklama", description);
            AddField(Schedule, "Atanan İHA", drone);
            AddField(Schedule, "Başlangıç Zamanı", start);
            AddField(Schedule, "Tahmini Bitiş Zamanı", end);
            AddField(Schedule, "Durum", status);
            Build();
        }

        protected override AppArea Area => AppArea.Missions;

        protected override EntityText Info => new("Görev",
            "Ad, konum ve tarihler zorunludur. Aynı İHA'ya saatleri çakışan iki açık görev verilemez.",
            AppIcons.Mission, "Ayrıntıları görmek için bir görev seçin. Konumda il veya ilçe adı geçerse görev haritada gösterilir.");

        protected override Report ExportReport => new MissionStatusReport();

        protected override IEnumerable<FilterPill<MissionRow>> Pills => new FilterPill<MissionRow>[]
        {
            new("Devam Eden", row => row.Status == DisplayText.MissionStatuses["In Progress"], StatusKind.Info),
            new("Planlanan", row => row.Status == DisplayText.MissionStatuses["Planned"], StatusKind.Neutral),
            new("Gecikmiş", row => row.Priority == MissionTiming.Critical, StatusKind.Critical),
            new("Tamamlanan", row => row.Status == DisplayText.MissionStatuses["Completed"], StatusKind.Good)
        };

        protected override FilterSpec? Filter => new("Durum", nameof(MissionRow.Status),
            DisplayText.MissionStatuses.Values, nameof(MissionRow.Start));

        protected override IEnumerable<ColumnSpec> ColumnSpecs => new ColumnSpec[]
        {
            new(nameof(MissionRow.Id), "No"), new(nameof(MissionRow.Name), "Görev Adı"),
            new(nameof(MissionRow.Drone), "Atanan İHA"), new(nameof(MissionRow.Location), "Konum"),
            new(nameof(MissionRow.Priority), "Öncelik"), new(nameof(MissionRow.Start), "Başlangıç", true),
            new(nameof(MissionRow.End), "Bitiş", true), new(nameof(MissionRow.Status), "Durum"),
            new(nameof(MissionRow.Elapsed), "Plan Süresi")
        };

        // Üstte harita ve özet, altta liste. Kısa pencerede yalnızca liste kalır.
        protected override Control BuildWorkspace(Control list)
        {
            TableLayoutPanel top = new() { Dock = DockStyle.Top, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 0, 0, 10) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiKit.Scale(300)));
            top.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            CardPanel mapCard = new("Operasyon Haritası", map) { Note = MissionMap.Explanation, Margin = new Padding(0, 0, 10, 0) };
            CardPanel summaryCard = new("Etkin Görev Özeti", summary) { Margin = Padding.Empty };
            top.Controls.Add(mapCard, 0, 0);
            top.Controls.Add(summaryCard, 1, 0);

            Panel workspace = new() { Dock = DockStyle.Fill };
            workspace.Controls.Add(list);
            workspace.Controls.Add(top);
            workspace.Resize += (sender, e) =>
            {
                top.Visible = workspace.Height >= UiKit.Scale(430);
                top.Height = (int)(workspace.Height * 0.47);
                top.ColumnStyles[1].Width = workspace.Width < UiKit.Scale(620) ? 0 : UiKit.Scale(workspace.Width < UiKit.Scale(900) ? 250 : 300);
            };
            return workspace;
        }

        protected override void OnEntitiesLoaded() => map.ShowMissions(Entities);

        protected override void OnSelected(Mission? mission)
        {
            map.Highlight(mission);
            summary.Show(() => Summary(mission));
        }

        protected override void OnThemeChanged() => summary.Show(() => Summary(Selected));

        // Seçili görev ya da süren görev; ilerleme plan saatlerinden hesaplanır.
        private string Summary(Mission? chosen)
        {
            DateTime now = DateTime.Now;
            Mission? active = chosen ?? Entities.Where(m => m.Status == "In Progress").OrderBy(m => m.PlannedEndDate).FirstOrDefault();
            Mission? next = Entities.Where(m => m.Status == "Planned" && m.PlannedStartDate >= now && m.Id != active?.Id)
                .OrderBy(m => m.PlannedStartDate).FirstOrDefault();
            string html = "<div class='page'>";
            if (active == null)
                html += "<div class='muted'>Şu anda süren görev yok.</div>";
            else
            {
                double? elapsed = MissionTiming.ElapsedPercent(active, now);
                Drone? assigned = drones.FirstOrDefault(d => d.Id == active.DroneId);
                html += $"<div class='summary'><div class='muted'>{(chosen == null ? "Süren görev" : "Seçili görev")}</div>" +
                        $"<div class='title' style='margin: 2px 0px 6px 0px;'>{Html.Text(active.Name)}</div>" +
                        Html.Badge(DisplayText.Translate(DisplayText.MissionStatuses, active.Status),
                            StatusStyle.KindOf(DisplayText.Translate(DisplayText.MissionStatuses, active.Status))) +
                        Html.Field("İHA", assigned == null ? "Atanmadı" : $"{assigned.Model} · %{assigned.BatteryLevel:0} batarya") +
                        Html.Field("Konum", ProvinceCatalog.SplitRoute(active.Location).Destination) +
                        (ProvinceCatalog.Route(active) is MissionRoute route
                            ? Html.Field("Planlanan rota", $"{route.Origin.Name} → {route.Destination.Name}") +
                              "<div class='muted'>Rota düz çizgidir · canlı GPS bağlı değil</div>"
                            : "") +
                        Html.Field("Zaman", $"{active.PlannedStartDate:dd.MM HH:mm} - {active.PlannedEndDate:dd.MM HH:mm}") +
                        (elapsed is double value
                            ? "<div class='row between' style='margin-top: 10px;'><div class='muted'>Planlanan sürenin geçen kısmı</div>" +
                              $"<div><b>%{value:0}</b></div></div><div class='track' style='margin-top: 6px;'>" +
                              $"<div class='bar barInfo' style='width: {(int)value}%;'></div></div>"
                            : "") + "</div>";
            }
            if (next != null)
                html += "<div class='summary' style='margin-top: 10px;'><div class='muted'>Sıradaki planlı görev</div>" +
                        $"<div style='margin-top: 2px;'><b>{Html.Text(next.Name)}</b></div>" +
                        $"<div class='muted'>{next.PlannedStartDate:dd.MM.yyyy HH:mm} · {Html.Text(next.Drone?.Model ?? "İHA atanmadı")}</div></div>";
            return html + "</div>";
        }

        protected override RecordDetail Describe(Mission mission)
        {
            MissionRow row = MissionRow.From(mission);
            return new(row.Name, row.Location, row.Status, new[]
            {
                ("İHA", row.Drone), ("Başlangıç", $"{row.Start:dd.MM.yyyy HH:mm}"),
                ("Bitiş", $"{row.End:dd.MM.yyyy HH:mm}"), ("Öncelik", $"{row.Priority} (tarihlerden hesaplanır)"),
                ("Haritada", ProvinceCatalog.Locate(row.Location)?.Label ?? "Konum bulunamadı"),
                ("Açıklama", row.Description)
            })
            {
                Warnings = OperationalAlerts.MissionWarnings(mission, Entities, DateTime.Now).ToList()
            };
        }

        protected override MissionRow ToRow(Mission entity) => MissionRow.From(entity);

        protected override void LoadChoices()
        {
            drones = new DroneRepository().GetAll();
            UiKit.Fill(drone, drones
                .Select(d => new Choice<int?>(d.Id, $"{d.DisplayName} · {DisplayText.Translate(DisplayText.DroneStatuses, d.Status)}"))
                .Prepend(new Choice<int?>(null, "(Atanmadı)")));
        }

        // Kaydetmeden önce de görülsün: seçilen İHA o saatlerde boş mu?
        protected override void OnInputsChanged()
        {
            if (UiKit.ReadDate(start) is not DateTime from || UiKit.ReadDate(end) is not DateTime to)
            {
                Editor.SetNotice("Başlangıç ve bitiş zamanını seçin.", StatusKind.Neutral);
                return;
            }
            Mission draft = new()
            {
                Id = Selected?.Id ?? 0, PlannedStartDate = from, PlannedEndDate = to,
                Status = UiKit.Selected<string>(status) ?? "Planned", DroneId = UiKit.Selected<int?>(drone)
            };
            Drone? assigned = drones.FirstOrDefault(d => d.Id == draft.DroneId);

            if (to < from)
                Editor.SetNotice("Bitiş zamanı başlangıçtan önce olamaz.", StatusKind.Critical);
            else if (draft.FindConflict(Entities) is Mission conflict)
                Editor.SetNotice($"Çakışma: {conflict.ConflictMessage}", StatusKind.Critical);
            else if (draft.DroneId == null)
                Editor.SetNotice("İHA atanmadı. Görev kaydedilebilir, İHA sonra atanabilir.", StatusKind.Neutral);
            else if (assigned?.IsInMaintenance == true && draft.IsOpen)
                Editor.SetNotice("Seçilen İHA şu anda bakımda; görev zamanına kadar hazır olmalıdır.", StatusKind.Warning);
            else
                Editor.SetNotice("Zamanlama ve İHA uygunluğu doğrulandı: çakışan görev yok." + PlaceNote(), StatusKind.Good);
        }

        // Yazılan konumun haritada nereye düştüğü; bulunamazsa bu da söylenir.
        private string PlaceNote()
        {
            string text = ProvinceCatalog.JoinRoute(origin.Text, location.Text);
            if (location.Text.Trim().Length == 0)
                return "";
            if (ProvinceCatalog.Route(new Mission { Location = text }) is MissionRoute route)
                return $"\nRota: {route.Origin.Path} → {route.Destination.Path}";
            MapPlace? place = ProvinceCatalog.Locate(text);
            return place == null ? "\nKonum haritada bulunamadı; il adı yazın." : $"\nHaritada: {place.Label}";
        }

        protected override Mission ReadInputs() => new()
        {
            Name = name.Text.Trim(),
            Location = ProvinceCatalog.JoinRoute(origin.Text, location.Text),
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
            (string? from, string to) = ProvinceCatalog.SplitRoute(mission.Location);
            origin.Text = from ?? "";
            location.Text = to;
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
            origin.Text = "";
            description.Text = "";
            DateTime hour = DateTime.Now.Date.AddHours(DateTime.Now.Hour + 1);
            start.EditValue = hour;
            end.EditValue = hour.AddHours(2);
            UiKit.Select(status, "Planned");
            UiKit.Select<int?>(drone, null);
        }
    }
}

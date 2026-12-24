using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraMap;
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
        private readonly ComboBoxEdit pilot = UiKit.CreateCombo();
        private readonly ComboBoxEdit type = UiKit.CreateCombo(DisplayText.MissionTypes);
        private readonly TextEdit latitude = new();
        private readonly TextEdit longitude = new();
        private readonly MissionMap map = new();
        private readonly HtmlView summary = new();
        private IReadOnlyList<Drone> drones = Array.Empty<Drone>();
        private DataSnapshot? snapshot;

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

            latitude.Properties.NullValuePrompt = "Örn. 38,67431 (boş bırakılabilir)";
            longitude.Properties.NullValuePrompt = "Örn. 39,22264";

            AddField(General, "Görev Adı", name);
            AddField(General, "Görev Türü", type);
            AddField(General, "Hedef Konum (il / ilçe / mahalle)", location);
            AddField(General, "Hedef Enlem (WGS84 · isteğe bağlı)", latitude);
            AddField(General, "Hedef Boylam (WGS84 · isteğe bağlı)", longitude);
            AddField(General, "Kalkış Noktası (isteğe bağlı · rota için)", origin);
            AddField(General, "Görev Talimatı ve Operasyon Notları", description);
            AddField(Schedule, "Atanan İHA", drone);
            AddField(Schedule, "Atanan Pilot", pilot);
            AddField(Schedule, "Başlangıç Zamanı", start);
            AddField(Schedule, "Tahmini Bitiş Zamanı", end);
            AddField(Schedule, "Durum", status);
            Build();
        }

        protected override AppArea Area => AppArea.Missions;

        protected override EntityText Info => new("Görev",
            "Ad, konum ve tarihler zorunludur. Akış: Planlandı → Onaylandı → Devam Ediyor → Tamamlandı (her aşamada İptal). " +
            "Onay için uçuşa elverişli İHA ve pilot gerekir. Aynı İHA veya pilota saatleri çakışan iki açık görev verilemez.",
            AppIcons.Mission, "Ayrıntıları görmek için bir görev seçin. Konumda il veya ilçe adı geçerse görev haritada gösterilir.");

        protected override Report ExportReport => new MissionStatusReport();

        protected override IEnumerable<FilterPill<MissionRow>> Pills => new FilterPill<MissionRow>[]
        {
            new("Devam Eden", row => row.Status == DisplayText.MissionStatuses["In Progress"], StatusKind.Info),
            new("Planlanan", row => row.Status == DisplayText.MissionStatuses["Planned"], StatusKind.Neutral),
            new("Onaylanan", row => row.Status == DisplayText.MissionStatuses["Approved"], StatusKind.Info),
            new("Gecikmiş", row => row.Priority == MissionTiming.Critical, StatusKind.Critical),
            new("Tamamlanan", row => row.Status == DisplayText.MissionStatuses["Completed"], StatusKind.Good)
        };

        protected override FilterSpec? Filter => new("Durum", nameof(MissionRow.Status),
            DisplayText.MissionStatuses.Values, nameof(MissionRow.Start));

        protected override IEnumerable<ColumnSpec> ColumnSpecs => new ColumnSpec[]
        {
            new(nameof(MissionRow.Id), "No"), new(nameof(MissionRow.Name), "Görev Adı"),
            new(nameof(MissionRow.Type), "Tür"), new(nameof(MissionRow.Drone), "Atanan İHA"),
            new(nameof(MissionRow.Pilot), "Pilot"), new(nameof(MissionRow.Location), "Konum"),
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
            map.ShowTracks(mission == null || snapshot == null ? Array.Empty<(string, List<GeoPoint>)>() : RecordedTracks(mission.Id, snapshot));
            RefreshStatusChoices(mission?.Status);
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
                ("Tür", row.Type), ("İHA", row.Drone), ("Pilot", row.Pilot),
                ("Başlangıç", $"{row.Start:dd.MM.yyyy HH:mm}"),
                ("Bitiş", $"{row.End:dd.MM.yyyy HH:mm}"), ("Öncelik", $"{row.Priority} (tarihlerden hesaplanır)"),
                ("Haritada", ProvinceCatalog.Locate(mission)?.Label ?? "Konum bulunamadı"),
                ("Uçuşlar", snapshot == null ? "-" : FlightSummary(mission.Id, snapshot)),
                ("Sonraki adım", NextStep(mission)),
                ("Açıklama", row.Description)
            })
            {
                Warnings = OperationalAlerts.MissionWarnings(mission, Entities, DateTime.Now).ToList()
            };
        }

        protected override MissionRow ToRow(Mission entity) => MissionRow.From(entity);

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
            drones = snapshot.Drones;
            UiKit.Fill(drone, drones
                .Select(d => new Choice<int?>(d.Id, DroneLabel(d)))
                .Prepend(new Choice<int?>(null, "(Atanmadı)")));
            UiKit.Fill(pilot, pilots
                .Select(p => new Choice<int?>(p.Id, p.Label))
                .Prepend(new Choice<int?>(null, "(Atanmadı)")));
        }

        // Listede İHA'nın uçuşa uygunluğu da görünür; uygun olmayan İHA onaylı göreve kaydedilemez.
        private string DroneLabel(Drone d)
        {
            Readiness readiness = snapshot!.ReadinessOf(d);
            return $"{d.DisplayName} · {DisplayText.Translate(DisplayText.DroneStatuses, d.Status)}" +
                   (readiness.CanFly ? "" : " · uçuşa uygun değil");
        }

        // Durum listesinde yalnızca geçerli geçişler bulunur (kural kayıt katmanında da denetlenir).
        private void RefreshStatusChoices(string? current)
        {
            UiKit.Fill(status, MissionWorkflow.AllowedFrom(current)
                .Select(s => new Choice<string>(s, DisplayText.Translate(DisplayText.MissionStatuses, s))));
            UiKit.Select(status, current ?? MissionWorkflow.Planned);
        }

        private static string FlightSummary(int missionId, DataSnapshot data)
        {
            List<Flight> flights = data.Flights.Where(f => f.MissionId == missionId).ToList();
            if (flights.Count == 0)
                return "Henüz uçuş yok";
            double minutes = flights.Where(f => f.LandingTime.HasValue).Sum(f => f.DurationMinutes);
            return $"{flights.Count} uçuş · {DisplayText.ShortDuration(minutes)}" + (flights.Any(f => f.IsInAir) ? " · biri havada" : "");
        }

        private static string NextStep(Mission mission) => mission.Status switch
        {
            MissionWorkflow.Planned => mission.DroneId == null || mission.PilotId == null ? "İHA ve pilot atayıp onaylayın" : "Görevi onaylayın",
            MissionWorkflow.Approved => "Uçuş kaydı açın (ilk uçuşla görev başlar) veya durumu Devam Ediyor yapın",
            MissionWorkflow.InProgress => "Uçuşlar bitince görevi Tamamlandı yapın",
            _ => "Kapalı görev · değiştirilemez"
        };

        // Görevin uçuş günlüklerinde kayıtlı koordinatlar, uçuş bazında zaman sırasıyla.
        private static IReadOnlyList<(string, List<GeoPoint>)> RecordedTracks(int missionId, DataSnapshot data)
        {
            HashSet<int> flights = data.Flights.Where(f => f.MissionId == missionId).Select(f => f.Id).ToHashSet();
            return data.Logs.Where(l => flights.Contains(l.FlightId) && l.HasPosition)
                .GroupBy(l => l.FlightId)
                .Select(g => (Flight.FormatNumber(g.Key), g.OrderBy(l => l.RecordedAt).Select(l => new GeoPoint(l.Latitude!.Value, l.Longitude!.Value)).ToList()))
                .ToList();
        }

        private static double? ReadCoordinate(TextEdit edit, string name)
        {
            string text = edit.Text.Trim().Replace(',', '.');
            if (text.Length == 0)
                return null;
            return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
                ? value
                : throw new InputValidationException($"{name} sayı olmalıdır (örn. 38,67431).");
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
                Status = UiKit.Selected<string>(status) ?? "Planned", DroneId = UiKit.Selected<int?>(drone),
                PilotId = UiKit.Selected<int?>(pilot)
            };
            Drone? assigned = drones.FirstOrDefault(d => d.Id == draft.DroneId);
            Readiness? readiness = assigned == null || snapshot == null ? null : snapshot.ReadinessOf(assigned);
            bool needsCrew = draft.Status is MissionWorkflow.Approved or MissionWorkflow.InProgress;

            if (Selected != null && MissionWorkflow.IsTerminal(Selected.Status))
                Editor.SetNotice("Bu görev kapandı (tamamlandı / iptal); değiştirilemez.", StatusKind.Neutral);
            else if (to < from)
                Editor.SetNotice("Bitiş zamanı başlangıçtan önce olamaz.", StatusKind.Critical);
            else if (draft.FindConflict(Entities) is Mission conflict)
                Editor.SetNotice($"Çakışma: {conflict.ConflictMessage}", StatusKind.Critical);
            else if (needsCrew && (draft.DroneId == null || draft.PilotId == null))
                Editor.SetNotice("Onaylanan veya başlayan göreve İHA ve pilot atanmalıdır.", StatusKind.Critical);
            else if (draft.DroneId == null)
                Editor.SetNotice("İHA atanmadı. Planlı görev kaydedilebilir; onaydan önce İHA ve pilot atayın.", StatusKind.Neutral);
            else if (readiness is { CanFly: false } && needsCrew)
                Editor.SetNotice($"İHA uçuşa uygun değil: {readiness.Reason}", StatusKind.Critical);
            else if (readiness is { CanFly: false })
                Editor.SetNotice($"Uyarı: {readiness.Reason} Görev onaylanmadan önce İHA hazır olmalıdır.", StatusKind.Warning);
            else if (readiness is { Warnings.Count: > 0 })
                Editor.SetNotice("Uyarı: " + string.Join(" ", readiness.Warnings) + PlaceNote(), StatusKind.Warning);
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
            DroneId = UiKit.Selected<int?>(drone),
            PilotId = UiKit.Selected<int?>(pilot),
            MissionType = UiKit.Selected<string>(type) ?? "",
            Latitude = ReadCoordinate(latitude, "Enlem"),
            Longitude = ReadCoordinate(longitude, "Boylam")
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
            RefreshStatusChoices(mission.Status);
            UiKit.Select(drone, mission.DroneId);
            UiKit.Select(pilot, mission.PilotId);
            UiKit.Select(type, mission.MissionType ?? "");
            latitude.Text = mission.Latitude?.ToString("0.000000", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) ?? "";
            longitude.Text = mission.Longitude?.ToString("0.000000", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) ?? "";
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
            RefreshStatusChoices(null);
            UiKit.Select<int?>(drone, null);
            UiKit.Select<int?>(pilot, null);
            UiKit.Select(type, "");
            latitude.Text = longitude.Text = "";
        }
    }
}

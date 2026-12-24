using DevExpress.Utils;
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
    // İHA filosu: üstte kartlar, altta tablo, sağda kayıt formu. Kartlar ve tablo aynı
    // kayıtların iki görünümüdür.
    public class DroneForm : CrudForm<Drone, DroneRow>
    {
        private const string Basic = "Temel Bilgiler";

        private readonly TextEdit model = new();
        private readonly TextEdit serial = new();
        private readonly SpinEdit battery = new();
        private readonly ComboBoxEdit status = UiKit.CreateCombo(DisplayText.DroneStatuses);
        private readonly HtmlView hardware = new();
        private readonly HtmlView telemetry = new();
        private readonly GridControl galleryGrid = new() { Dock = DockStyle.Fill };
        private readonly TileView gallery;
        private Dictionary<int, DroneRow> stats = new();
        private Panel galleryArea = null!;

        public DroneForm() : base(new DroneRepository())
        {
            battery.Properties.MinValue = 0;
            battery.Properties.MaxValue = 100;
            model.Properties.NullValuePrompt = "Örn. DJI Matrice 350 RTK";
            serial.Properties.NullValuePrompt = "Örn. SN-2026-001";

            AddField(Basic, "İHA Model Adı", model);
            AddField(Basic, "Seri Numarası", serial);
            AddField(Basic, "Batarya Durumu (%) · son ölçüm", battery);
            AddField(Basic, "Durum", status);
            Editor.AddView("Donanım", hardware);
            Editor.AddView("Telemetri", telemetry);

            gallery = DroneCards.CreateGallery(galleryGrid);
            galleryGrid.MainView = gallery;
            AddCommand(new("Görünüm", "Kartlar", AppIcons.Cards, () => galleryArea.Visible = !galleryArea.Visible)
                { Hint = "Üstteki İHA kartlarını gösterir veya gizler." });
            Build();
            AttachView(gallery);
        }

        protected override AppArea Area => AppArea.Drones;
        protected override string? DetailTab => null;     // ayrıntılar Donanım sekmesindedir

        protected override EntityText Info => new("İHA",
            "Model ve seri numarası zorunludur. Seri numarası her İHA için benzersiz olmalıdır.",
            AppIcons.DroneImage,
            "Bilgilerini görmek için bir İHA seçin. Yeni İHA için formu doldurup Ekle / Kaydet'e basın.");

        protected override Report ExportReport => new DroneInventoryReport();

        protected override IEnumerable<FilterPill<DroneRow>> Pills => new FilterPill<DroneRow>[]
        {
            new("Aktif", row => !IsInMaintenance(row), StatusKind.Good),
            new("Bakımda", IsInMaintenance, StatusKind.Warning),
            new("Görevde", row => row.Status == DisplayText.DroneStatuses["In Mission"], StatusKind.Info)
        };

        private static bool IsInMaintenance(DroneRow row) =>
            row.Status == DisplayText.DroneStatuses["Maintenance"] || row.Status == DisplayText.DroneStatuses["Maintenance Test"];

        protected override FilterSpec? Filter =>
            new("Durum", nameof(DroneRow.Status), DisplayText.DroneStatuses.Values);

        // Kartlar sığmayacak kadar kısa pencerede yalnızca tablo görünür.
        protected override Control BuildWorkspace(Control list)
        {
            Panel workspace = new() { Dock = DockStyle.Fill };
            galleryArea = new Panel { Dock = DockStyle.Top, Height = UiKit.Scale(262), Padding = new Padding(0, 0, 0, 10) };
            galleryArea.Controls.Add(galleryGrid);
            workspace.Controls.Add(list);
            workspace.Controls.Add(galleryArea);
            workspace.Resize += (sender, e) =>
                galleryArea.Height = workspace.Height < UiKit.Scale(440) ? 0 : UiKit.Scale(262);
            return workspace;
        }

        // Kartlardaki uçuş sayıları ve günlük oranı kayıtlardan hesaplanır.
        protected override void PrepareChoices()
        {
            DataSnapshot data = new SnapshotService().Load();
            stats = data.Drones.ToDictionary(drone => drone.Id, drone =>
            {
                List<Flight> flights = data.Flights.Where(f => f.DroneId == drone.Id).ToList();
                List<FlightLog> logs = data.Logs.Where(log => log.Flight?.DroneId == drone.Id).ToList();
                return DroneRow.From(drone) with
                {
                    FlightCount = flights.Count,
                    FlightHours = flights.Where(f => f.LandingTime.HasValue).Sum(f => f.DurationMinutes) / 60,
                    LastFlight = flights.Count == 0 ? null : flights.Max(f => f.TakeoffTime).ToLocalTime(),
                    CleanLogPercent = logs.Count == 0 ? null
                        : 100.0 * logs.Count(log => log.EventType is not ("Warning" or "Error")) / logs.Count
                };
            });
        }

        protected override DroneRow ToRow(Drone entity) => stats.GetValueOrDefault(entity.Id) ?? DroneRow.From(entity);

        protected override IEnumerable<ColumnSpec> ColumnSpecs => new ColumnSpec[]
        {
            new(nameof(DroneRow.Id), "No"), new(nameof(DroneRow.Model), "Model Adı"),
            new(nameof(DroneRow.SerialNumber), "Seri Numarası"), new(nameof(DroneRow.Battery), "Batarya"),
            new(nameof(DroneRow.Status), "Durum"), new(nameof(DroneRow.LastFlightText), "Son Uçuş"),
            new(nameof(DroneRow.FlightCount), "Uçuş Sayısı")
        };

        protected override RecordDetail Describe(Drone drone)
        {
            DroneRow row = ToRow(drone);
            return new(drone.Model, drone.SerialNumber, DisplayText.Translate(DisplayText.DroneStatuses, drone.Status), new[]
            {
                ("Kayıt No", $"{drone.Id}"), ("Uçuş sayısı", $"{row.FlightCount}"),
                ("Toplam uçuş", $"{row.FlightHours:0.#} saat"), ("Son uçuş", row.LastFlightText),
                ("Sorunsuz günlük", row.CleanLogPercent is double clean ? $"%{clean:0}" : "Günlük yok"),
                ("Faydalı yük", "Kayıt alanı yok"), ("Motor sağlığı", "Kayıt alanı yok")
            })
            {
                Battery = drone.BatteryLevel,
                Warnings = drone.BatteryLevel <= OperationalAlerts.LowBattery
                    ? new[] { "Batarya düşük: uçuştan önce şarj edin" }
                    : Array.Empty<string>()
            };
        }

        protected override void OnSelected(Drone? drone)
        {
            hardware.Show(() => drone == null
                ? "<div class='page'><div class='muted'>Donanım bilgisi için bir İHA seçin.</div></div>"
                : DetailPanel.Build(Describe(drone)));
            telemetry.Show(() => Telemetry(drone));
        }

        // Uygulama İHA'ya bağlanmaz; canlı değer yerine bu durum açıkça yazılır.
        private static string Telemetry(Drone? drone) =>
            "<div class='page'><div class='row between'><div class='title'>Canlı Telemetri</div>" +
            Html.Badge("Bağlantı yok", StatusKind.Neutral) + "</div>" +
            "<div class='muted' style='margin: 8px 0px 10px 0px;'>Bu sürüm İHA'lara bağlanmaz. GPS, hız ve irtifa " +
            "verisi alınmaz; aşağıdaki alanlar bu yüzden boştur.</div>" +
            Html.Field("GPS konumu", "Veri yok") + Html.Field("Hız", "Veri yok") + Html.Field("İrtifa", "Veri yok") +
            Html.Field("Canlı batarya", "Veri yok") +
            Html.Field("Kayıtlı batarya", drone == null ? "-" : $"%{drone.BatteryLevel:0} (elle girilen son ölçüm)") + "</div>";

        protected override void OnThemeChanged() => DroneCards.ApplyTheme(gallery);

        protected override Drone ReadInputs() =>
            new(model.Text.Trim(), serial.Text.Trim(), (double)battery.Value)
            {
                Status = UiKit.Selected<string>(status) ?? ""
            };

        protected override void ShowInputs(Drone drone)
        {
            model.Text = drone.Model;
            serial.Text = drone.SerialNumber;
            battery.Value = (decimal)drone.BatteryLevel;
            UiKit.Select(status, drone.Status);
        }

        protected override void ClearInputs()
        {
            model.Text = "";
            serial.Text = "";
            battery.Value = 100;
            UiKit.Select(status, "Available");
        }
    }
}

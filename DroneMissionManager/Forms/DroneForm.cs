using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    // İHA filosu: kart galerisi ve tablo aynı kayıtların iki görünümüdür.
    public class DroneForm : CrudForm<Drone, DroneRow>
    {
        private readonly TextEdit model = new();
        private readonly TextEdit serial = new();
        private readonly SpinEdit battery = new();
        private readonly ComboBoxEdit status = UiKit.CreateCombo(DisplayText.DroneStatuses);
        private readonly TileView gallery;

        public DroneForm() : base(new DroneRepository())
        {
            battery.Properties.MinValue = 0;
            battery.Properties.MaxValue = 100;

            AddField("Model", model);
            AddField("Seri Numarası", serial);
            AddField("Batarya (%)", battery);
            AddField("Durum", status);

            AddCommand(new("Görünüm", "Kartlar", AppIcons.Cards, () => ShowView(cards: true))
                { Hint = "İHA'ları görselli kartlar olarak gösterir." });
            AddCommand(new("Görünüm", "Tablo", AppIcons.Table, () => ShowView(cards: false))
                { Hint = "İHA'ları sıralanabilir ve aranabilir tablo olarak gösterir." });
            Build();

            gallery = DroneCards.CreateGallery(Grid);
            gallery.ItemClick += (sender, e) => SelectRow(gallery.GetRow(e.Item.RowHandle));
            gallery.ItemDoubleClick += (sender, e) => OpenEditor(isNew: false);
            AttachView(gallery);
            Grid.MainView = gallery;
        }

        protected override EntityText Info => new("İHA",
            "Model ve seri numarası zorunludur. Seri numarası her İHA için benzersiz olmalıdır.\n\n" +
            "Batarya değeri elle girilen son ölçümdür; İHA'dan canlı okunmaz.",
            AppIcons.DroneImage,
            "Bilgilerini görmek için bir İHA'ya tıklayın. Düzenlemek için çift tıklayın.");

        protected override int EditorHeight => 440;

        protected override FilterSpec? Filter =>
            new("Durum", nameof(DroneRow.Status), DisplayText.DroneStatuses.Values);

        protected override RecordDetail Describe(Drone drone) => new(
            drone.Model, drone.SerialNumber,
            DisplayText.Translate(DisplayText.DroneStatuses, drone.Status),
            new[] { ("Kayıt No", $"{drone.Id}"), ("Canlı bağlantı", "Yok") })
        {
            Battery = drone.BatteryLevel,
            Warnings = drone.BatteryLevel <= OperationalAlerts.LowBattery
                ? new[] { "Batarya düşük: uçuştan önce şarj edin" }
                : Array.Empty<string>()
        };

        protected override void OnThemeChanged() => DroneCards.ApplyTheme(gallery);

        private void ShowView(bool cards)
        {
            Grid.MainView = cards ? gallery : View;
            ClearSelection();
        }

        protected override IEnumerable<ColumnSpec> ColumnSpecs => Columns.Drones;
        protected override DroneRow ToRow(Drone entity) => DroneRow.From(entity);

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

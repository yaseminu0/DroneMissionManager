using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    public class DroneForm : CrudForm<Drone, DroneRow>
    {
        private readonly TextEdit model = new();
        private readonly TextEdit serial = new();
        private readonly SpinEdit battery = new();
        private readonly ComboBoxEdit status = UiKit.CreateCombo(DisplayText.DroneStatuses);

        public DroneForm() : base(new DroneRepository())
        {
            battery.Properties.MinValue = 0;
            battery.Properties.MaxValue = 100;

            AddField("Model", model);
            AddField("Seri Numarası", serial);
            AddField("Batarya (%)", battery);
            AddField("Durum", status);
            Build();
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

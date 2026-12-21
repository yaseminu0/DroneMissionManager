using DroneMissionManager.Common;

namespace DroneMissionManager.Models
{
    public class Drone : EntityBase
    {
        // Kapsülleme: alanlar gizli, değerler özellikler üzerinden denetlenir.
        private string _model = "";
        private string _serialNumber = "";
        private double _batteryLevel;

        public string Model
        {
            get => _model;
            set
            {
                Require(!string.IsNullOrWhiteSpace(value), "İHA modeli boş olamaz.");
                _model = value;
            }
        }

        public string SerialNumber
        {
            get => _serialNumber;
            set
            {
                Require(!string.IsNullOrWhiteSpace(value), "Seri numarası boş olamaz.");
                _serialNumber = value;
            }
        }

        public double BatteryLevel
        {
            get => _batteryLevel;
            set
            {
                Require(value >= 0 && value <= 100, "Batarya seviyesi 0-100 arasında olmalıdır.");
                _batteryLevel = value;
            }
        }

        public string Status { get; set; } = "Available";

        // Bakımda veya test aşamasında olan İHA uçamaz.
        public bool IsInMaintenance => Status is "Maintenance" or "Maintenance Test";

        public Drone()
        {
        }

        public Drone(string model, string serialNumber, double batteryLevel)
        {
            Model = model;
            SerialNumber = serialNumber;
            BatteryLevel = batteryLevel;
        }

        public override string DisplayName => $"{Model} - {SerialNumber}";

        public override void Validate()
        {
            Require(!string.IsNullOrWhiteSpace(Model), "İHA modeli boş olamaz.");
            Require(!string.IsNullOrWhiteSpace(SerialNumber), "Seri numarası boş olamaz.");
            Require(DisplayText.DroneStatuses.ContainsKey(Status), "Geçerli bir İHA durumu seçin.");
        }
    }
}

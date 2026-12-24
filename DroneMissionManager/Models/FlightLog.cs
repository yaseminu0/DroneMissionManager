namespace DroneMissionManager.Models
{
    public class FlightLog : EntityBase
    {
        public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
        public string EventType { get; set; } = "";
        public string Message { get; set; } = "";

        // İsteğe bağlı ölçümler. Yalnızca gerçekten kaydedilmiş/aktarılmış değerler girilir;
        // boş alan "ölçüm yok" demektir, sıfır değildir.
        public double? AltitudeMeters { get; set; }
        public double? SpeedMps { get; set; }
        public double? BatteryPercent { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }

        // Elle girildi mi, uçuş kaydı dosyasından mı aktarıldı?
        public string Source { get; set; } = "Manual";

        public bool HasPosition => Latitude.HasValue && Longitude.HasValue;

        public int FlightId { get; set; }
        public Flight? Flight { get; set; }

        public override string DisplayName => $"Günlük #{Id}";

        public override void Validate()
        {
            Require(FlightId > 0, "Lütfen bir uçuş seçin.");
            Require(!string.IsNullOrWhiteSpace(EventType), "Lütfen olay türünü seçin.");
            Require(!string.IsNullOrWhiteSpace(Message), "Lütfen açıklama girin.");
            Require(Latitude.HasValue == Longitude.HasValue, "Konum için enlem ve boylamın ikisi de girilmelidir.");
            Require(Latitude is null || Latitude is >= -90 and <= 90, "Enlem -90 ile 90 arasında olmalıdır.");
            Require(Longitude is null || Longitude is >= -180 and <= 180, "Boylam -180 ile 180 arasında olmalıdır.");
            Require(BatteryPercent is null || BatteryPercent is >= 0 and <= 100, "Batarya yüzdesi 0-100 arasında olmalıdır.");
            Require(SpeedMps is null || SpeedMps >= 0, "Hız negatif olamaz.");
            Require(AltitudeMeters is null || AltitudeMeters is >= -500 and <= 10000, "İrtifa -500 ile 10000 m arasında olmalıdır.");
            Require(Common.DisplayText.LogSources.ContainsKey(Source), "Geçersiz kayıt kaynağı.");
        }
    }
}

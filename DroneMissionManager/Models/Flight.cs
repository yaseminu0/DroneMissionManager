namespace DroneMissionManager.Models
{
    public class Flight : EntityBase
    {
        public DateTime TakeoffTime { get; set; }
        public DateTime? LandingTime { get; set; }
        public double DurationMinutes { get; set; }
        public string Notes { get; set; } = "";

        public int DroneId { get; set; }
        public Drone? Drone { get; set; }

        public int? MissionId { get; set; }
        public Mission? Mission { get; set; }

        public override string DisplayName => $"Uçuş #{Id} - {Drone?.Model ?? "İHA"}";

        // İniş yoksa süre 0'dır; süre her zaman tarihlerden hesaplanır.
        public void CalculateDuration() =>
            DurationMinutes = LandingTime.HasValue ? (LandingTime.Value - TakeoffTime).TotalMinutes : 0;

        public override void Validate()
        {
            Require(DroneId > 0, "Lütfen bir İHA seçin.");
            Require(TakeoffTime != default, "Lütfen kalkış tarihini girin.");
            Require(LandingTime == null || LandingTime > TakeoffTime,
                "İniş tarihi kalkış tarihinden sonra olmalıdır.");
        }
    }
}

namespace DroneMissionManager.Models
{
    public class FlightLog : EntityBase
    {
        public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
        public string EventType { get; set; } = "";
        public string Message { get; set; } = "";

        public int FlightId { get; set; }
        public Flight? Flight { get; set; }

        public override string DisplayName => $"Günlük #{Id}";

        public override void Validate()
        {
            Require(FlightId > 0, "Lütfen bir uçuş seçin.");
            Require(!string.IsNullOrWhiteSpace(EventType), "Lütfen olay türünü seçin.");
            Require(!string.IsNullOrWhiteSpace(Message), "Lütfen açıklama girin.");
        }
    }
}

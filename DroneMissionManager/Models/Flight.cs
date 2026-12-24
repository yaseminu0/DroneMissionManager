namespace DroneMissionManager.Models
{
    public class Flight : EntityBase
    {
        public const string InAir = "In Air";
        public const string Landed = "Landed";

        public DateTime TakeoffTime { get; set; }
        public DateTime? LandingTime { get; set; }

        // Kalkış ve inişten hesaplanır; kayıt katmanı her kayıtta yeniden hesaplar.
        public double DurationMinutes { get; set; }
        public string Notes { get; set; } = "";

        public int DroneId { get; set; }
        public Drone? Drone { get; set; }

        public int? MissionId { get; set; }
        public Mission? Mission { get; set; }

        // Uçuşu yapan pilot (Kullanıcılar tablosundaki operatör ya da yönetici).
        public int? PilotId { get; set; }
        public User? Pilot { get; set; }

        // Uçuş öncesi kontrol listesi: onaylanan maddelerin anahtarları (virgülle) ve onaylayan.
        public string PreflightChecks { get; set; } = "";
        public DateTime? PreflightCompletedAt { get; set; }
        public int? PreflightById { get; set; }

        public string FlightNumber => FormatNumber(Id);
        public string Status => LandingTime.HasValue ? Landed : InAir;
        public bool IsInAir => !LandingTime.HasValue;

        public static string FormatNumber(int id) => id > 0 ? $"UÇ-{id:0000}" : "Yeni uçuş";

        public override string DisplayName => $"{FlightNumber} - {Drone?.Model ?? "İHA"}";

        public void CalculateDuration() =>
            DurationMinutes = LandingTime.HasValue ? Math.Max(0, (LandingTime.Value - TakeoffTime).TotalMinutes) : 0;

        public override void Validate()
        {
            Require(DroneId > 0, "Lütfen bir İHA seçin.");
            Require(TakeoffTime != default, "Lütfen kalkış tarihini girin.");
            Require(LandingTime == null || LandingTime > TakeoffTime,
                "İniş tarihi kalkış tarihinden sonra olmalıdır.");
        }
    }

    // Uçuş öncesi kontrol listesi. Zorunlu maddelerin hepsi onaylanmadan yeni uçuş kaydedilmez.
    public static class PreflightChecklist
    {
        public sealed record Item(string Key, string Text, bool Mandatory);

        public static readonly IReadOnlyList<Item> Items = new Item[]
        {
            new("airframe", "Gövde, pervaneler ve motorlar hasarsız", true),
            new("battery", "Batarya yeterli şarjlı ve sağlam takılı", true),
            new("gnss", "GNSS / pusula kalibrasyonu ve uydu sayısı yeterli", true),
            new("link", "Kumanda ve video bağlantısı test edildi", true),
            new("payload", "Faydalı yük / kamera sabitlendi", true),
            new("airspace", "Hava sahası, hava durumu ve izinler kontrol edildi", true),
            new("mission", "Görev planı ve dönüş noktası (RTH) gözden geçirildi", true),
            new("observer", "Gözlemci / ekip brifingi yapıldı", false)
        };

        public static IReadOnlyList<string> Parse(string? checks) =>
            (checks ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        public static string Join(IEnumerable<string> keys) =>
            string.Join(",", Items.Select(item => item.Key).Where(keys.Contains));

        public static IEnumerable<Item> Missing(string? checks)
        {
            IReadOnlyList<string> done = Parse(checks);
            return Items.Where(item => item.Mandatory && !done.Contains(item.Key));
        }
    }
}

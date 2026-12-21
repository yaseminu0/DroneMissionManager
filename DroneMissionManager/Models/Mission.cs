using DroneMissionManager.Common;

namespace DroneMissionManager.Models
{
    public class Mission : EntityBase
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Location { get; set; } = "";
        public DateTime PlannedStartDate { get; set; }
        public DateTime PlannedEndDate { get; set; }
        public string Status { get; set; } = "Planned";

        // İHA ilişkisi (isteğe bağlı)
        public int? DroneId { get; set; }
        public Drone? Drone { get; set; }

        public override string DisplayName => Name;

        // Süren veya planlanan görev İHA'yı meşgul eder; biten ve iptal edilen etmez.
        public bool IsOpen => Status is "Planned" or "In Progress";

        public string ConflictMessage =>
            $"İHA bu saatlerde başka görevde: {Name} ({PlannedStartDate:dd.MM.yyyy HH:mm} - {PlannedEndDate:dd.MM.yyyy HH:mm}). " +
            "Saati veya İHA'yı değiştirin.";

        // Aynı İHA'nın, saatleri bu görevle kesişen ilk açık görevi. Biri bittiği anda
        // başlayan görev çakışma sayılmaz.
        public Mission? FindConflict(IEnumerable<Mission> missions) =>
            !IsOpen || DroneId == null
                ? null
                : missions.FirstOrDefault(other =>
                    other.Id != Id && other.IsOpen && other.DroneId == DroneId &&
                    other.PlannedStartDate < PlannedEndDate && PlannedStartDate < other.PlannedEndDate);

        public override void Validate()
        {
            Require(!string.IsNullOrWhiteSpace(Name), "Görev adı boş olamaz.");
            Require(!string.IsNullOrWhiteSpace(Location), "Konum boş olamaz.");
            Require(PlannedEndDate >= PlannedStartDate, "Bitiş tarihi başlangıç tarihinden önce olamaz.");
            Require(DisplayText.MissionStatuses.ContainsKey(Status), "Geçerli bir görev durumu seçin.");
        }
    }
}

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

        public override void Validate()
        {
            Require(!string.IsNullOrWhiteSpace(Name), "Görev adı boş olamaz.");
            Require(!string.IsNullOrWhiteSpace(Location), "Konum boş olamaz.");
            Require(PlannedEndDate >= PlannedStartDate, "Bitiş tarihi başlangıç tarihinden önce olamaz.");
            Require(DisplayText.MissionStatuses.ContainsKey(Status), "Geçerli bir görev durumu seçin.");
        }
    }
}

using DroneMissionManager.Common;

namespace DroneMissionManager.Models;

// Bir İHA'nın bakım kaydı: arıza/iş tanımı, yapılan iş, değişen parçalar ve uçuşa elverişlilik onayı.
// Açık kayıt varken İHA uçuşa çıkarılamaz; kayıt kapanınca İHA kendiliğinden "Müsait" olmaz,
// "Bakımı Tamamlandı" durumuna geçer ve yetkili kişi hizmete alır.
public class MaintenanceRecord : EntityBase
{
    public int DroneId { get; set; }
    public Drone? Drone { get; set; }

    public string MaintenanceType { get; set; } = "Scheduled";
    public string Status { get; set; } = "Open";

    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public int? TechnicianId { get; set; }
    public User? Technician { get; set; }

    public string Problem { get; set; } = "";
    public string WorkPerformed { get; set; } = "";
    public string ReplacedParts { get; set; } = "";

    // Bir sonraki bakım: tarih ve/veya toplam uçuş saati eşiği.
    public DateTime? NextDueDate { get; set; }
    public double? NextDueFlightHours { get; set; }

    // Kapanışta teknisyenin "uçuşa elverişli" onayı.
    public bool Airworthy { get; set; }

    public bool IsOpen => Status != "Completed";

    public override string DisplayName =>
        $"Bakım #{Id} - {Drone?.Model ?? "İHA"} ({DisplayText.Translate(DisplayText.MaintenanceTypes, MaintenanceType)})";

    public override void Validate()
    {
        Require(DroneId > 0, "Lütfen bir İHA seçin.");
        Require(DisplayText.MaintenanceTypes.ContainsKey(MaintenanceType), "Geçerli bir bakım türü seçin.");
        Require(DisplayText.MaintenanceStatuses.ContainsKey(Status), "Geçerli bir bakım durumu seçin.");
        Require(!string.IsNullOrWhiteSpace(Problem), "Arıza / bakım nedenini yazın.");
        Require(NextDueFlightHours is null || NextDueFlightHours > 0, "Sonraki bakım saati pozitif olmalıdır.");
        if (Status == "Completed")
        {
            Require(!string.IsNullOrWhiteSpace(WorkPerformed), "Bakımı tamamlamak için yapılan işi yazın.");
            Require(Airworthy, "Bakımı tamamlamak için uçuşa elverişlilik onayını işaretleyin.");
        }
        Require(CompletedAt == null || CompletedAt >= OpenedAt, "Bitiş tarihi açılış tarihinden önce olamaz.");
    }
}

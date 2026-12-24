namespace DroneMissionManager.Models;

// Denetim kaydı: kim, ne zaman, hangi kayıtta, ne yaptı ve sonuç. Parola, kod, parola özeti
// veya SMTP bilgisi asla yazılmaz. Kayıtlar yalnızca eklenir; uygulamada düzenleme/silme yoktur.
public class AuditEntry
{
    public long Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public int? UserId { get; set; }
    public string Username { get; set; } = "";
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public int? EntityId { get; set; }
    public string Summary { get; set; } = "";
    public bool Succeeded { get; set; } = true;
}

using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;

namespace DroneMissionManager.Services;

// Önemli işlemlerin denetim kaydı (AuditLog tablosu). Kayıt işlemleri aynı veritabanı işleminde
// (Add) yazılır: kayıt geri alınırsa denetim satırı da geri alınır. Giriş, parola ve yetki
// olayları kendi bağlantısıyla (Write) yazılır. Denetim yazılamazsa işlem durmaz; hata günlüğe gider.
public static class AuditService
{
    public static void Add(AppDbContext db, string action, string entity, int? entityId, string summary, bool succeeded = true) =>
        db.AuditLog.Add(Create(action, entity, entityId, summary, succeeded, UserSession.Current?.Id, UserSession.Current?.Username));

    public static void Write(string action, string entity, int? entityId, string summary, bool succeeded = true,
        int? userId = null, string? username = null)
    {
        try
        {
            using AppDbContext db = new();
            db.AuditLog.Add(Create(action, entity, entityId, summary, succeeded,
                userId ?? UserSession.Current?.Id, username ?? UserSession.Current?.Username));
            db.SaveChanges();
        }
        catch (Exception exception)
        {
            AppLog.Error(exception, $"Denetim kaydı yazılamadı ({action} {entity})");
        }
    }

    // Admin denetim ekranı için son kayıtlar.
    public static List<AuditEntry> Recent(int count = 1000)
    {
        UserSession.DemandView(AppArea.Audit);
        using AppDbContext db = new();
        return db.AuditLog.OrderByDescending(a => a.At).Take(count).ToList();
    }

    private static AuditEntry Create(string action, string entity, int? entityId, string summary, bool succeeded, int? userId, string? username) => new()
    {
        At = DateTime.UtcNow,
        UserId = userId,
        Username = Trim(username ?? "", 60),
        Action = Trim(action, 40),
        Entity = Trim(entity, 40),
        EntityId = entityId,
        Summary = Trim(summary, 400),
        Succeeded = succeeded
    };

    private static string Trim(string value, int max) => value.Length <= max ? value : value[..max];
}

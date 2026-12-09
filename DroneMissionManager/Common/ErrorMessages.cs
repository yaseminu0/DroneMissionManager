using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DroneMissionManager.Common;

// Teknik ayrıntıları (ve bağlantı bilgilerini) kullanıcıdan gizler.
public static class ErrorMessages
{
    public static string From(Exception exception) => exception switch
    {
        DomainException => exception.Message,
        DbUpdateException { InnerException: PostgresException { SqlState: "23505" } } =>
            "Bu kayıt zaten mevcut (seri numarası benzersiz olmalıdır).",
        DbUpdateException { InnerException: PostgresException { SqlState: "23503" } } =>
            "Bağlı kayıtlar nedeniyle işlem yapılamadı.",
        DbUpdateException => "Kayıt veritabanına yazılamadı.",
        NpgsqlException => "Veritabanına bağlanılamadı. PostgreSQL hizmetini kontrol edin.",
        { InnerException: NpgsqlException } =>
            "Veritabanına bağlanılamadı. PostgreSQL hizmetini kontrol edin.",
        _ => "Beklenmeyen bir hata oluştu."
    };
}

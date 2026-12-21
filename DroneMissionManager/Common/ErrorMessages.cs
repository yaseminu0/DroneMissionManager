using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DroneMissionManager.Common;

// Teknik ayrıntıları (ve bağlantı bilgilerini) kullanıcıdan gizler.
public static class ErrorMessages
{
    public static string From(Exception exception) => exception switch
    {
        DomainException => exception.Message,
        _ when IsConcurrentChange(exception) =>
            "Aynı anda başka bir kullanıcı da kayıt yaptı. Listeyi yenileyip tekrar deneyin.",
        DbUpdateException { InnerException: PostgresException { SqlState: "23505", TableName: "Users" } } =>
            "Bu kullanıcı adı veya e-posta başka bir hesapta kullanılıyor.",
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

    // PostgreSQL 40001: eş zamanlı iki işlemden biri geri alındı.
    private static bool IsConcurrentChange(Exception? exception)
    {
        for (; exception != null; exception = exception.InnerException)
        {
            if (exception is PostgresException { SqlState: "40001" })
                return true;
        }
        return false;
    }
}

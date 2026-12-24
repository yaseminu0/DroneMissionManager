using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace DroneMissionManager.Repositories;

// Generic + soyut sınıf (Template Method): ortak CRUD akışı burada, farklılıklar alt sınıflarda.
//  • Okuma da yetki ister (DemandView); yalnızca menüyü gizlemek yetmez.
//  • Kural denetimi, kayıt ve denetim (audit) satırı aynı Serializable işlemdedir.
//  • Güncellemede istemcinin okuduğu Version (xmin) gönderilir; arada başkası kaydettiyse
//    DbUpdateConcurrencyException oluşur ve kullanıcıdan listeyi yenilemesi istenir.
public abstract class RepositoryBase<T> : IRepository<T> where T : EntityBase
{
    public List<T> GetAll()
    {
        UserSession.DemandView(Area);
        using var db = new AppDbContext();
        return Query(db).AsNoTracking().AsEnumerable().Select(Prepare).ToList();
    }

    public T? Get(int id)
    {
        UserSession.DemandView(Area);
        using var db = new AppDbContext();
        T? entity = Query(db).AsNoTracking().FirstOrDefault(e => e.Id == id);
        return entity == null ? null : Prepare(entity);
    }

    public void Add(T entity)
    {
        UserSession.DemandEdit(Area);
        entity.Validate();
        using var db = new AppDbContext();
        using IDbContextTransaction transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        EnsureCanSave(db, entity, null);
        BeforeSave(db, entity, null);
        db.Set<T>().Add(entity);
        db.SaveChanges();
        AfterSave(db, entity, null);
        AuditService.Add(db, "Create", typeof(T).Name, entity.Id, Describe(entity));
        db.SaveChanges();
        transaction.Commit();
    }

    public void Update(T entity)
    {
        UserSession.DemandEdit(Area);
        entity.Validate();
        using var db = new AppDbContext();
        using IDbContextTransaction transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        T previous = db.Set<T>().AsNoTracking().FirstOrDefault(e => e.Id == entity.Id)
            ?? throw new BusinessRuleException("Kayıt bulunamadı. Listeyi yenileyin.");
        if (entity.Version != 0 && entity.Version != previous.Version)
            throw new DbUpdateConcurrencyException(ConcurrencyMessage);
        EnsureCanSave(db, entity, previous);
        BeforeSave(db, entity, previous);
        T target = Find(db, entity.Id);
        // İyimser eşzamanlılık: SQL UPDATE "WHERE xmin = <okunan değer>" ile çalışır.
        db.Entry(target).Property(nameof(EntityBase.Version)).OriginalValue =
            entity.Version != 0 ? entity.Version : previous.Version;
        CopyValues(entity, target);
        db.SaveChanges();
        AfterSave(db, target, previous);
        AuditService.Add(db, "Update", typeof(T).Name, entity.Id, Describe(target, previous));
        db.SaveChanges();
        transaction.Commit();
    }

    public void Delete(int id)
    {
        UserSession.DemandDelete(Area);
        using var db = new AppDbContext();
        using IDbContextTransaction transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        T entity = Find(db, id);
        EnsureCanDelete(db, entity);
        string summary = Describe(entity);
        db.Set<T>().Remove(entity);
        db.SaveChanges();
        AuditService.Add(db, "Delete", typeof(T).Name, id, summary);
        db.SaveChanges();
        transaction.Commit();
    }

    public const string ConcurrencyMessage = "Bu kayıt siz düzenlerken başka bir kullanıcı tarafından değiştirildi. Listeyi yenileyip tekrar deneyin.";

    // Çok biçimlilik: her alt sınıf kendi sorgusunu ve kurallarını tanımlar.
    protected abstract AppArea Area { get; }
    protected abstract IQueryable<T> Query(AppDbContext db);
    protected abstract void CopyValues(T source, T target);

    // Kayıt kuralları: previous, güncellemede veritabanındaki önceki hâldir (eklemede null).
    protected virtual void EnsureCanSave(AppDbContext db, T entity, T? previous) { }

    // Kaydetmeden hemen önce türetilmiş değerleri hesaplar (ör. uçuş süresi).
    protected virtual void BeforeSave(AppDbContext db, T entity, T? previous) { }

    // Kayıttan sonra, aynı işlem içinde bağlı kayıtları günceller (ör. İHA durumu).
    protected virtual void AfterSave(AppDbContext db, T entity, T? previous) { }

    protected virtual void EnsureCanDelete(AppDbContext db, T entity) { }

    // Arayüze gitmeden önce hassas alanları temizler (ör. parola özeti).
    protected virtual T Prepare(T entity) => entity;

    // Denetim kaydındaki kısa açıklama. Hassas alan içermemelidir.
    protected virtual string Describe(T entity, T? previous = null) => entity.DisplayName;

    private static T Find(AppDbContext db, int id) =>
        db.Set<T>().Find(id)
        ?? throw new BusinessRuleException("Kayıt bulunamadı. Listeyi yenileyin.");
}

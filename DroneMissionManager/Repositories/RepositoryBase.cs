using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace DroneMissionManager.Repositories;

// Generic + soyut sınıf: ortak CRUD burada, farklılıklar alt sınıflarda.
public abstract class RepositoryBase<T> : IRepository<T> where T : EntityBase
{
    public List<T> GetAll()
    {
        using var db = new AppDbContext();
        return Query(db).AsNoTracking().ToList();
    }

    // Kural denetimi ile kayıt aynı işlemdedir; iki kullanıcı aynı anda kaydetse bile
    // denetim atlanmaz (Serializable).
    public void Add(T entity)
    {
        UserSession.DemandEdit(Area);
        entity.Validate();
        using var db = new AppDbContext();
        using IDbContextTransaction transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        EnsureCanSave(db, entity);
        db.Set<T>().Add(entity);
        db.SaveChanges();
        transaction.Commit();
    }

    public void Update(T entity)
    {
        UserSession.DemandEdit(Area);
        entity.Validate();
        using var db = new AppDbContext();
        using IDbContextTransaction transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        EnsureCanSave(db, entity);
        CopyValues(entity, Find(db, entity.Id));
        db.SaveChanges();
        transaction.Commit();
    }

    public void Delete(int id)
    {
        UserSession.DemandDelete(Area);
        using var db = new AppDbContext();
        T entity = Find(db, id);
        EnsureCanDelete(db, entity);
        db.Set<T>().Remove(entity);
        db.SaveChanges();
    }

    // Çok biçimlilik: her alt sınıf kendi sorgusunu ve kurallarını tanımlar.
    protected abstract AppArea Area { get; }

    protected abstract IQueryable<T> Query(AppDbContext db);

    protected abstract void CopyValues(T source, T target);

    protected virtual void EnsureCanSave(AppDbContext db, T entity)
    {
    }

    protected virtual void EnsureCanDelete(AppDbContext db, T entity)
    {
    }

    private static T Find(AppDbContext db, int id) =>
        db.Set<T>().Find(id)
        ?? throw new BusinessRuleException("Kayıt bulunamadı. Listeyi yenileyin.");
}

using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories;

// Generic + soyut sınıf: ortak CRUD burada, farklılıklar alt sınıflarda.
public abstract class RepositoryBase<T> : IRepository<T> where T : EntityBase
{
    public List<T> GetAll()
    {
        using var db = new AppDbContext();
        return Query(db).AsNoTracking().ToList();
    }

    public void Add(T entity)
    {
        entity.Validate();
        using var db = new AppDbContext();
        db.Set<T>().Add(entity);
        db.SaveChanges();
    }

    public void Update(T entity)
    {
        entity.Validate();
        using var db = new AppDbContext();
        CopyValues(entity, Find(db, entity.Id));
        db.SaveChanges();
    }

    public void Delete(int id)
    {
        using var db = new AppDbContext();
        T entity = Find(db, id);
        EnsureCanDelete(db, entity);
        db.Set<T>().Remove(entity);
        db.SaveChanges();
    }

    // Çok biçimlilik: her alt sınıf kendi sorgusunu ve kurallarını tanımlar.
    protected abstract IQueryable<T> Query(AppDbContext db);

    protected abstract void CopyValues(T source, T target);

    protected virtual void EnsureCanDelete(AppDbContext db, T entity)
    {
    }

    private static T Find(AppDbContext db, int id) =>
        db.Set<T>().Find(id)
        ?? throw new BusinessRuleException("Kayıt bulunamadı. Listeyi yenileyin.");
}

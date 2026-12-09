using DroneMissionManager.Models;

namespace DroneMissionManager.Repositories;

public interface IRepository<T> where T : EntityBase
{
    List<T> GetAll();
    void Add(T entity);
    void Update(T entity);
    void Delete(int id);
}

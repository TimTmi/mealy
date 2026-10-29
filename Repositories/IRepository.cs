using System;
using System.Collections.Generic;

namespace mealy.Repositories;

public interface IRepository<T>
    where T : IEntity
{
    IReadOnlyList<T> GetAll();
    T? GetById(Guid id);
    void Upsert(T entity);
    void Delete(Guid id);
}
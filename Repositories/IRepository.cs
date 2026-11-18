using System;
using System.Collections.Generic;

namespace mealy.Repositories;

public interface IRepository<T>
    where T : IEntity
{
    IReadOnlyList<T> GetAll();
    T? GetById(Guid id);

    /// <summary>Inserts or replaces the entity, including the children it owns.</summary>
    /// <exception cref="DuplicateEntityException">A value that must be unique is already taken.</exception>
    void Upsert(T entity);

    /// <summary>Deletes the entity and the children it owns; deleting a missing id does nothing.</summary>
    /// <exception cref="EntityInUseException">Another entity still references it.</exception>
    void Delete(Guid id);
}

using System;

namespace mealy.Repositories;

/// <summary>A repository whose rows have an order the user sets: <see cref="IRepository{T}.GetAll"/> returns them in it, new rows go last.</summary>
public interface IOrderedRepository<T> : IRepository<T>
    where T : IEntity
{
    /// <summary>Moves the row <paramref name="offset"/> places (negative = earlier), stopping at either end.</summary>
    void Move(Guid id, int offset);
}

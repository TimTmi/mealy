using System;
using System.Collections.Generic;

namespace mealy.Repositories;

internal static class References
{
    /// <summary>
    /// Resolves referenced entities by id through their own repository, loading each id once per resolver.
    /// A missing reference means the database broke its foreign keys, so it throws.
    /// </summary>
    public static Func<Guid, T> Resolver<T>(IRepository<T> repository)
        where T : class, IEntity
    {
        var cache = new Dictionary<Guid, T>();
        return id =>
        {
            if (!cache.TryGetValue(id, out var entity))
            {
                entity = repository.GetById(id)
                    ?? throw new InvalidOperationException($"Referenced {typeof(T).Name} {id} does not exist.");
                cache[id] = entity;
            }

            return entity;
        };
    }
}

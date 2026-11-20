using System;

namespace mealy.Repositories;

/// <summary>Thrown when deleting an entity that other entities still reference.</summary>
public sealed class EntityInUseException(string entityName, Guid id, Exception inner)
    : InvalidOperationException($"{entityName} {id} is still in use and cannot be deleted.", inner);

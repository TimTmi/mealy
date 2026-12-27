using System;

namespace mealy.Repositories;

/// <summary>
/// Thrown when saving an entity would duplicate a value that must be unique
/// (a lookup or ingredient name, ignoring case, or a plan's date).
/// </summary>
public sealed class DuplicateEntityException(string entityName, Exception inner)
    : InvalidOperationException($"Another {entityName} already has this value.", inner);

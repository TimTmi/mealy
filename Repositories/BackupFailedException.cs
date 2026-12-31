using System;

namespace mealy.Repositories;

/// <summary>Thrown when the backup before clearing could not be made, so nothing was cleared.</summary>
public sealed class BackupFailedException(Exception inner)
    : InvalidOperationException($"The backup could not be saved: {inner.Message}", inner);

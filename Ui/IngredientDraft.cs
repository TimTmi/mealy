using System;

namespace mealy.Ui;

/// <summary>An ingredient being added or edited; unit and category stay null until picked.</summary>
public sealed record IngredientDraft(string Name, Guid? UnitId, Guid? CategoryId);

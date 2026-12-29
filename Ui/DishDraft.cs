using System;
using System.Collections.Generic;

namespace mealy.Ui;

/// <summary>A dish being added or edited, as typed: the category stays null until picked, amounts are unparsed.</summary>
public sealed record DishDraft(string Name, Guid? CategoryId, IReadOnlyList<(Guid IngredientId, string Amount)> Lines);

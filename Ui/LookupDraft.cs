namespace mealy.Ui;

/// <summary>A lookup being added or edited: its name, and the colour and icon keys of a styled lookup (D14).</summary>
public sealed record LookupDraft(string Name, string? Color = null, string? Icon = null);

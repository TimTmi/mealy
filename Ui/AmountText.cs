using System.Globalization;

namespace mealy.Ui;

/// <summary>How amounts are typed and shown: '.' or ',' as the decimal point, no trailing zeros.</summary>
public static class AmountText
{
    public static string Format(decimal amount) =>
        amount.ToString("0.############################", CultureInfo.InvariantCulture);

    /// <summary>A positive decimal, e.g. "200", "0.5" or "1,25"; no thousands separators.</summary>
    public static bool TryParse(string text, out decimal amount) =>
        decimal.TryParse(
            text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount)
        && amount > 0;
}

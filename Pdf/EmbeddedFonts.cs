using System.IO;
using PdfSharp.Fonts;

namespace mealy.Pdf;

/// <summary>
/// Gives PDFsharp the app's own Noto Sans, for any family asked for. It is built into the assembly, so a PDF comes
/// out the same on every machine, and covers Vietnamese and other Latin, Greek and Cyrillic text.
/// </summary>
internal sealed class EmbeddedFonts : IFontResolver
{
    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
        new(isBold ? "NotoSans-Bold" : "NotoSans-Regular");

    public byte[] GetFont(string faceName)
    {
        using var font = typeof(EmbeddedFonts).Assembly.GetManifestResourceStream(faceName)
            ?? throw new FileNotFoundException($"Font {faceName} is not in the assembly.");
        using var bytes = new MemoryStream();
        font.CopyTo(bytes);
        return bytes.ToArray();
    }
}

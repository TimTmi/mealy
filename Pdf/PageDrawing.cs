using System;
using System.Collections.Generic;
using PdfSharp.Drawing;

namespace mealy.Pdf;

/// <summary>What goes on one page, in order. Kept as steps, so a layout can be tried before anything is drawn.</summary>
internal sealed class PageDrawing : List<Action<XGraphics>>;

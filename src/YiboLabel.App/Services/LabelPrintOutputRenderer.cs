using System.Drawing;
using YiboLabel.App.Models;

namespace YiboLabel.App.Services;

public sealed class LabelPrintOutputRenderer
{
    private readonly TsplBuilder tsplBuilder;

    public LabelPrintOutputRenderer(TsplBuilder tsplBuilder)
    {
        this.tsplBuilder = tsplBuilder;
    }

    public LabelPrintOutput Render(LabelDocument document, PrinterEndpoint target)
    {
        return ResolveOutputKind(target) switch
        {
            LabelPrintOutputKind.Tspl => new TsplOutput(tsplBuilder.Build(document)),
            LabelPrintOutputKind.Bitmap => new BitmapOutput(tsplBuilder.RenderBitmap(document)),
            LabelPrintOutputKind.Pdf => new PdfOutput([]),
            _ => throw new InvalidOperationException($"Unsupported print output for {target.DisplayName}.")
        };
    }

    public static LabelPrintOutputKind ResolveOutputKind(PrinterEndpoint target)
    {
        if (target.ChannelKind == "vendor-usb" && target.Capabilities.SupportsRawTspl)
        {
            return LabelPrintOutputKind.Tspl;
        }

        if (target.Capabilities.SupportsBitmap)
        {
            return LabelPrintOutputKind.Bitmap;
        }

        if (target.Capabilities.SupportsPdf)
        {
            return LabelPrintOutputKind.Pdf;
        }

        throw new InvalidOperationException($"Print target does not expose a supported output format: {target.DisplayName}");
    }
}

public enum LabelPrintOutputKind
{
    Tspl,
    Bitmap,
    Pdf
}

public abstract class LabelPrintOutput : IDisposable
{
    protected LabelPrintOutput(string kind, string format)
    {
        Kind = kind;
        Format = format;
    }

    public string Kind { get; }

    public string Format { get; }

    public virtual void Dispose()
    {
    }
}

public sealed class TsplOutput : LabelPrintOutput
{
    public TsplOutput(byte[] payload)
        : base("tspl", "TSPL")
    {
        Payload = payload;
    }

    public byte[] Payload { get; }
}

public sealed class BitmapOutput : LabelPrintOutput
{
    public BitmapOutput(Bitmap bitmap)
        : base("bitmap", "Bitmap")
    {
        Bitmap = bitmap;
    }

    public Bitmap Bitmap { get; }

    public override void Dispose()
    {
        Bitmap.Dispose();
    }
}

public sealed class PdfOutput : LabelPrintOutput
{
    public PdfOutput(byte[] payload)
        : base("pdf", "PDF")
    {
        Payload = payload;
    }

    public byte[] Payload { get; }
}

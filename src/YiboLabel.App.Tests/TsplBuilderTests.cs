using System.Text;
using YiboLabel.App.Models;
using YiboLabel.App.Services;
using Xunit;

namespace YiboLabel.App.Tests;

public sealed class TsplBuilderTests
{
    [Fact]
    public void ConvertPointSizeToPixels_UsesPrinterDpi()
    {
        var pixels = TsplBuilder.ConvertPointSizeToPixels(24);

        Assert.Equal(67.67f, pixels, 2);
    }

    [Fact]
    public void Build_ImageElement_EmbedsBinaryBitmapPayload()
    {
        var builder = new TsplBuilder();
        var document = new LabelDocument
        {
            Name = "Bitmap Label",
            WidthMm = 40,
            HeightMm = 30,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 0,
            PrintInvert = false,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements =
            [
                new ImageElement
                {
                    Id = "image",
                    X = 2,
                    Y = 2,
                    Width = 10,
                    Height = 10,
                    DataUrl = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR4nGNgYAAAAAMAASsJTYQAAAAASUVORK5CYII="
                }
            ]
        };

        var payload = builder.Build(document);
        var ascii = Encoding.ASCII.GetString(payload);
        const string bitmapCommandPrefix = "BITMAP 0,0,40,240,0,";
        var bitmapOffset = FindSequence(payload, Encoding.ASCII.GetBytes(bitmapCommandPrefix));
        var printOffset = FindSequence(payload, Encoding.ASCII.GetBytes("PRINT 1,1"));

        Assert.True(bitmapOffset >= 0);
        Assert.True(printOffset > bitmapOffset);
        Assert.Contains("PRINT 1,1", ascii);
 
        var bitmapPayloadStart = bitmapOffset + Encoding.ASCII.GetByteCount(bitmapCommandPrefix);
        var bitmapPayloadLength = printOffset - 2 - bitmapPayloadStart;
        Assert.True(bitmapPayloadLength > 0);
    }

    [Fact]
    public void Build_PrintOffset_ChangesRasterizedOutput()
    {
        var builder = new TsplBuilder();
        var baseDocument = new LabelDocument
        {
            Name = "Offset Label",
            WidthMm = 40,
            HeightMm = 30,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 0,
            PrintInvert = false,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements =
            [
                new RectangleElement
                {
                    Id = "box",
                    X = 0,
                    Y = 0,
                    Width = 8,
                    Height = 8,
                    Thickness = 1
                }
            ]
        };

        var shiftedDocument = new LabelDocument
        {
            Name = baseDocument.Name,
            WidthMm = baseDocument.WidthMm,
            HeightMm = baseDocument.HeightMm,
            Copies = baseDocument.Copies,
            Darkness = baseDocument.Darkness,
            GapMm = baseDocument.GapMm,
            PrintRotation = baseDocument.PrintRotation,
            PrintInvert = baseDocument.PrintInvert,
            PrintOffsetXMm = 2,
            PrintOffsetYMm = 1,
            Elements = baseDocument.Elements
        };

        var basePayload = builder.Build(baseDocument);
        var shiftedPayload = builder.Build(shiftedDocument);

        Assert.NotEqual(basePayload, shiftedPayload);
    }

    [Fact]
    public void Build_RotatedDocument_SwapsSizeToMatchBitmapSurface()
    {
        var builder = new TsplBuilder();
        var document = new LabelDocument
        {
            Name = "Rotated Label",
            WidthMm = 70,
            HeightMm = 50,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 90,
            PrintInvert = false,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements =
            [
                new TextElement
                {
                    Id = "title",
                    X = 2,
                    Y = 2,
                    Width = 30,
                    Height = 6,
                    Text = "Rotation",
                    FontSize = 12,
                    FontFamily = "Microsoft YaHei",
                    Align = "left"
                }
            ]
        };

        var payload = builder.Build(document);
        var ascii = Encoding.ASCII.GetString(payload);

        Assert.Contains("SIZE 50 mm,70 mm", ascii);
        Assert.Contains("BITMAP 0,0,", ascii);
    }

    [Fact]
    public void RenderBitmap_ReturnsPrintableBitmapSurface()
    {
        var builder = new TsplBuilder();
        var document = new LabelDocument
        {
            Name = "Windows Queue Label",
            WidthMm = 40,
            HeightMm = 30,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 0,
            PrintInvert = false,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements =
            [
                new TextElement
                {
                    Id = "title",
                    X = 2,
                    Y = 2,
                    Width = 30,
                    Height = 6,
                    Text = "System Print",
                    FontSize = 12,
                    FontFamily = "Microsoft YaHei",
                    Align = "left"
                }
            ]
        };

        using var bitmap = builder.RenderBitmap(document);

        Assert.True(bitmap.Width > 0);
        Assert.True(bitmap.Height > 0);
        Assert.Equal(203, bitmap.HorizontalResolution, 0);
        Assert.Equal(203, bitmap.VerticalResolution, 0);
    }

    [Fact]
    public void RenderBitmap_InvertsFullSurfaceAfterRotation()
    {
        var builder = new TsplBuilder();
        var document = new LabelDocument
        {
            Name = "Inverted Rotated Label",
            WidthMm = 40,
            HeightMm = 30,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 90,
            PrintInvert = true,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements = []
        };

        using var bitmap = builder.RenderBitmap(document);

        Assert.Equal(30, Math.Round(bitmap.Width / TsplBuilder.PrinterDpi * 25.4));
        Assert.Equal(40, Math.Round(bitmap.Height / TsplBuilder.PrinterDpi * 25.4));
        Assert.True(bitmap.GetPixel(1, 1).GetBrightness() < 0.05);
        Assert.True(bitmap.GetPixel(bitmap.Width - 2, bitmap.Height - 2).GetBrightness() < 0.05);
    }

    [Fact]
    public void Build_UsesLightBitsForHbQ2BitmapPayload()
    {
        var builder = new TsplBuilder();

        var payload = ExtractBitmapPayload(builder.Build(CreateBlankDocument(printInvert: false)));

        Assert.NotEmpty(payload);
        Assert.All(payload, value => Assert.Equal(0xFF, value));
    }

    [Fact]
    public void Build_PrintInvertInvertsHbQ2BitmapPayload()
    {
        var builder = new TsplBuilder();

        var payload = ExtractBitmapPayload(builder.Build(CreateBlankDocument(printInvert: true)));

        Assert.NotEmpty(payload);
        Assert.All(payload, value => Assert.Equal(0x00, value));
    }

    [Fact]
    public void LabelPrintOutputRenderer_UsesTsplForVendorUsbTargets()
    {
        var renderer = new LabelPrintOutputRenderer(new TsplBuilder());

        using var output = renderer.Render(CreateOutputDocument(), CreatePrinter("vendor-usb", supportsRawTspl: true, supportsBitmap: false, supportsPdf: false));

        var tspl = Assert.IsType<TsplOutput>(output);
        Assert.Equal("tspl", tspl.Kind);
        Assert.Equal("TSPL", tspl.Format);
        Assert.Contains("PRINT 1,1", Encoding.ASCII.GetString(tspl.Payload));
    }

    [Fact]
    public void LabelPrintOutputRenderer_UsesBitmapForWindowsQueueTargets()
    {
        var renderer = new LabelPrintOutputRenderer(new TsplBuilder());

        using var output = renderer.Render(CreateOutputDocument(), CreatePrinter("windows-queue", supportsRawTspl: false, supportsBitmap: true, supportsPdf: true));

        var bitmap = Assert.IsType<BitmapOutput>(output);
        Assert.Equal("bitmap", bitmap.Kind);
        Assert.Equal("Bitmap", bitmap.Format);
        Assert.True(bitmap.Bitmap.Width > 0);
        Assert.True(bitmap.Bitmap.Height > 0);
    }

    private static int FindSequence(byte[] haystack, byte[] needle, int startIndex = 0)
    {
        for (var index = startIndex; index <= haystack.Length - needle.Length; index++)
        {
            var matched = true;
            for (var offset = 0; offset < needle.Length; offset++)
            {
                if (haystack[index + offset] == needle[offset])
                {
                    continue;
                }

                matched = false;
                break;
            }

            if (matched)
            {
                return index;
            }
        }

        return -1;
    }

    private static byte[] ExtractBitmapPayload(byte[] payload)
    {
        var bitmapOffset = FindSequence(payload, Encoding.ASCII.GetBytes("BITMAP 0,0,"));
        Assert.True(bitmapOffset >= 0);
        var bitmapHeaderEnd = FindSequence(payload, Encoding.ASCII.GetBytes("\r\n"), bitmapOffset);
        Assert.True(bitmapHeaderEnd > bitmapOffset);
        var printOffset = FindSequence(payload, Encoding.ASCII.GetBytes("PRINT 1,1"), bitmapHeaderEnd);
        Assert.True(printOffset > bitmapHeaderEnd);

        var payloadStart = bitmapHeaderEnd + 2;
        var payloadEnd = printOffset - 2;
        return payload[payloadStart..payloadEnd];
    }

    private static LabelDocument CreateBlankDocument(bool printInvert)
    {
        return new LabelDocument
        {
            Name = "Blank Label",
            WidthMm = 40,
            HeightMm = 30,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 0,
            PrintInvert = printInvert,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements = []
        };
    }

    private static LabelDocument CreateOutputDocument()
    {
        return new LabelDocument
        {
            Name = "Output Label",
            WidthMm = 40,
            HeightMm = 30,
            Copies = 1,
            Darkness = 8,
            GapMm = 2,
            PrintRotation = 0,
            PrintInvert = false,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements =
            [
                new TextElement
                {
                    Id = "title",
                    X = 2,
                    Y = 2,
                    Width = 30,
                    Height = 6,
                    Text = "Output",
                    FontSize = 12,
                    FontFamily = "Microsoft YaHei",
                    Align = "left"
                }
            ]
        };
    }

    private static PrinterEndpoint CreatePrinter(string channelKind, bool supportsRawTspl, bool supportsBitmap, bool supportsPdf)
    {
        return new PrinterEndpoint
        {
            Id = $"{channelKind}:test",
            TargetId = $"{channelKind}:test",
            DisplayName = "Test Printer",
            DevicePath = channelKind == "vendor-usb" ? @"\\?\usb#test" : null,
            QueueName = channelKind == "windows-queue" ? "Test Queue" : null,
            ChannelKind = channelKind,
            Identity = "test",
            Capabilities = new PrintTargetCapabilities
            {
                OutputFormats = supportsRawTspl ? ["tspl"] : supportsBitmap ? ["bitmap", "pdf"] : [],
                Dpi = [203],
                PaperKinds = ["label"],
                SupportsRawTspl = supportsRawTspl,
                SupportsBitmap = supportsBitmap,
                SupportsPdf = supportsPdf,
                SupportsCalibration = supportsRawTspl
            },
            Status = new PrintTargetStatus
            {
                State = "available",
                Message = "available"
            },
            DriverName = "test",
            IsAvailable = true,
            StatusMessage = "available"
        };
    }
}

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using YiboLabel.App.Models;

namespace YiboLabel.App.Services;

public sealed class WindowsQueuePrinterChannel
{
    private readonly LabelPrintOutputRenderer outputRenderer;

    public WindowsQueuePrinterChannel(LabelPrintOutputRenderer outputRenderer)
    {
        this.outputRenderer = outputRenderer;
    }

    public PrintResult PrintLabel(LabelDocument document, PrinterEndpoint target)
    {
        if (target.ChannelKind != "windows-queue")
        {
            throw new InvalidOperationException($"Print target is not a Windows queue: {target.DisplayName}");
        }

        if (string.IsNullOrWhiteSpace(target.QueueName))
        {
            throw new InvalidOperationException($"Windows queue target is missing queue name: {target.DisplayName}");
        }

        using var output = outputRenderer.Render(document, target);
        if (output is not BitmapOutput bitmapOutput)
        {
            throw new InvalidOperationException($"Windows queue requires bitmap output but resolved {output.Format}: {target.DisplayName}");
        }

        PrintBitmap(target.QueueName, document, bitmapOutput.Bitmap, document.Copies);
        return new PrintResult
        {
            PrintTargetId = target.TargetId,
            ChannelKind = target.ChannelKind,
            DisplayName = target.DisplayName,
            DevicePath = target.QueueName,
            Copies = document.Copies,
            TsplPath = string.Empty,
            OutputKind = output.Kind,
            OutputFormat = output.Format,
            AgentOutput = "Windows print queue job submitted."
        };
    }

    public PrintResult PrintTestPage(PrinterEndpoint target)
    {
        if (target.ChannelKind != "windows-queue")
        {
            throw new InvalidOperationException($"Print target is not a Windows queue: {target.DisplayName}");
        }

        if (string.IsNullOrWhiteSpace(target.QueueName))
        {
            throw new InvalidOperationException($"Windows queue target is missing queue name: {target.DisplayName}");
        }

        using var bitmap = CreateTestPageBitmap(target.DisplayName);
        var document = new LabelDocument
        {
            Name = "YiboLabel 系统打印测试页",
            WidthMm = 70,
            HeightMm = 50,
            Copies = 1,
            Darkness = 8,
            GapMm = 0,
            PrintRotation = 0,
            PrintInvert = false,
            PrintOffsetXMm = 0,
            PrintOffsetYMm = 0,
            Elements = []
        };

        PrintBitmap(target.QueueName, document, bitmap, copies: 1);
        return new PrintResult
        {
            PrintTargetId = target.TargetId,
            ChannelKind = target.ChannelKind,
            DisplayName = target.DisplayName,
            DevicePath = target.QueueName,
            Copies = 1,
            TsplPath = string.Empty,
            OutputKind = "bitmap",
            OutputFormat = "Bitmap",
            AgentOutput = "Windows print queue test page submitted."
        };
    }

    private static void PrintBitmap(string queueName, LabelDocument document, Bitmap bitmap, int copies)
    {
        using var printDocument = new PrintDocument();
        printDocument.PrinterSettings.PrinterName = queueName;
        printDocument.PrinterSettings.Copies = (short)Math.Clamp(copies, 1, short.MaxValue);

        if (!printDocument.PrinterSettings.IsValid)
        {
            throw new InvalidOperationException($"Windows print queue is not valid: {queueName}");
        }

        printDocument.PrintController = new StandardPrintController();
        printDocument.OriginAtMargins = false;
        var pageSettings = ResolvePageSettings(document);
        var margin = ToHundredthsOfInch(pageSettings.MarginMm);
        printDocument.DefaultPageSettings.Margins = new Margins(margin, margin, margin, margin);
        printDocument.DefaultPageSettings.Landscape = pageSettings.Landscape;
        printDocument.DefaultPageSettings.PaperSize = new PaperSize(
            pageSettings.PaperName,
            ToHundredthsOfInch(pageSettings.PaperWidthMm),
            ToHundredthsOfInch(pageSettings.PaperHeightMm));

        printDocument.PrintPage += (_, eventArgs) =>
        {
            var graphics = eventArgs.Graphics;
            if (graphics is null)
            {
                throw new InvalidOperationException("Windows print graphics context was not created.");
            }

            graphics.PageUnit = GraphicsUnit.Display;
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;

            var imageWidth = ToHundredthsOfInch(document.WidthMm);
            var imageHeight = ToHundredthsOfInch(document.HeightMm);
            var availableBounds = Rectangle.Inflate(eventArgs.PageBounds, -margin, -margin);
            if (availableBounds.Width <= 0 || availableBounds.Height <= 0)
            {
                availableBounds = eventArgs.PageBounds;
            }

            var scale = ResolveScale(pageSettings.ScaleMode, availableBounds, imageWidth, imageHeight);
            var drawWidth = Math.Max(1, (int)Math.Round(imageWidth * scale));
            var drawHeight = Math.Max(1, (int)Math.Round(imageHeight * scale));
            var drawBounds = new Rectangle(
                availableBounds.Left + Math.Max(0, (availableBounds.Width - drawWidth) / 2),
                availableBounds.Top + Math.Max(0, (availableBounds.Height - drawHeight) / 2),
                drawWidth,
                drawHeight);
            graphics.DrawImage(bitmap, drawBounds);
            eventArgs.HasMorePages = false;
        };

        printDocument.Print();
    }

    private static WindowsPageSettings ResolvePageSettings(LabelDocument document)
    {
        var paperKind = (document.SystemPrintPaperKind ?? "label").Trim().ToLowerInvariant();
        var (paperName, paperWidthMm, paperHeightMm) = paperKind switch
        {
            "a4" => ("A4", 210.0, 297.0),
            "letter" => ("Letter", 215.9, 279.4),
            _ => ("YiboLabel", document.WidthMm, document.HeightMm)
        };

        var orientation = (document.SystemPrintOrientation ?? "auto").Trim().ToLowerInvariant();
        var landscape = orientation switch
        {
            "landscape" => true,
            "portrait" => false,
            _ => document.WidthMm > document.HeightMm && paperWidthMm < paperHeightMm
        };

        return new WindowsPageSettings(
            paperName,
            paperWidthMm,
            paperHeightMm,
            Math.Clamp(document.SystemPrintMarginMm, 0, 50),
            NormalizeScaleMode(document.SystemPrintScaleMode),
            landscape);
    }

    private static double ResolveScale(string scaleMode, Rectangle availableBounds, int imageWidth, int imageHeight)
    {
        var xScale = availableBounds.Width / Math.Max(1d, imageWidth);
        var yScale = availableBounds.Height / Math.Max(1d, imageHeight);
        return scaleMode switch
        {
            "fit" => Math.Min(xScale, yScale),
            "fill" => Math.Max(xScale, yScale),
            _ => 1d
        };
    }

    private static string NormalizeScaleMode(string scaleMode)
    {
        var normalized = (scaleMode ?? "actual").Trim().ToLowerInvariant();
        return normalized is "fit" or "fill" ? normalized : "actual";
    }

    private static Bitmap CreateTestPageBitmap(string targetName)
    {
        var widthDots = Math.Max(8, (int)Math.Round(70 * TsplBuilder.PrinterDpi / 25.4));
        var heightDots = Math.Max(8, (int)Math.Round(50 * TsplBuilder.PrinterDpi / 25.4));
        var bitmap = new Bitmap(widthDots, heightDots);
        bitmap.SetResolution((float)TsplBuilder.PrinterDpi, (float)TsplBuilder.PrinterDpi);

        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.White);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;

        using var titleFont = new Font("Microsoft YaHei UI", 28, FontStyle.Bold, GraphicsUnit.Pixel);
        using var bodyFont = new Font("Microsoft YaHei UI", 18, FontStyle.Regular, GraphicsUnit.Pixel);
        using var pen = new Pen(Color.Black, 3);
        using var brush = new SolidBrush(Color.Black);

        graphics.DrawRectangle(pen, 12, 12, widthDots - 24, heightDots - 24);
        graphics.DrawString("YiboLabel 系统打印测试", titleFont, brush, 28, 32);
        graphics.DrawString(targetName, bodyFont, brush, 28, 82);
        graphics.DrawString(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss"), bodyFont, brush, 28, 114);
        graphics.DrawLine(pen, 28, heightDots - 70, widthDots - 28, heightDots - 70);
        graphics.DrawString("Windows Queue", bodyFont, brush, 28, heightDots - 58);

        return bitmap;
    }

    private static int ToHundredthsOfInch(double millimeters)
    {
        return Math.Max(1, (int)Math.Round(millimeters / 25.4 * 100));
    }

    private sealed record WindowsPageSettings(
        string PaperName,
        double PaperWidthMm,
        double PaperHeightMm,
        double MarginMm,
        string ScaleMode,
        bool Landscape);
}

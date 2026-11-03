using System.Drawing.Printing;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using YiboLabel.App.Models;

namespace YiboLabel.App.Services;

public sealed class PrinterDiscoveryService
{
    private const string PrintersRegistryKey = @"SYSTEM\CurrentControlSet\Control\Print\Printers";

    public async Task<IReadOnlyList<PrinterEndpoint>> GetKnownPrintersAsync(VendorUsbPrinterChannel vendorUsbPrinterChannel, CancellationToken cancellationToken)
    {
        var discovered = new List<PrinterEndpoint>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        discovered.AddRange(ReadWindowsQueueTargets());

        foreach (var candidate in ReadCandidatesFromVendorConfig(GetVendorPrinterPropertyJsonPath()))
        {
            if (!string.IsNullOrWhiteSpace(candidate.DevicePath) && seenPaths.Add(candidate.DevicePath))
            {
                discovered.Add(candidate);
            }
        }

        foreach (var candidate in ReadCandidatesFromPrinterRegistry())
        {
            if (!string.IsNullOrWhiteSpace(candidate.DevicePath) && seenPaths.Add(candidate.DevicePath))
            {
                discovered.Add(candidate);
            }
        }

        var probes = discovered.Select(async printer =>
        {
            if (printer.ChannelKind != "vendor-usb")
            {
                return printer;
            }

            if (string.IsNullOrWhiteSpace(printer.DevicePath))
            {
                return WithStatus(printer, false, "不可用", "缺少厂商 USB devicePath。");
            }

            var probe = await vendorUsbPrinterChannel.ProbeAsync(printer, cancellationToken);
            return WithStatus(
                printer,
                probe.IsAvailable,
                probe.IsAvailable ? "在线" : "离线",
                probe.IsAvailable ? "在线 · USB 连接正常" : $"离线 · {probe.Message}",
                probe.Message);
        });

        return await Task.WhenAll(probes);
    }

    internal static string GetVendorPrinterPropertyJsonPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Dlabel",
            "PrinterDefaultProperty.json");
    }

    internal static IEnumerable<PrinterEndpoint> ReadCandidatesFromVendorConfig(string vendorPrinterPropertyJson)
    {
        if (!File.Exists(vendorPrinterPropertyJson))
        {
            yield break;
        }

        using var stream = File.OpenRead(vendorPrinterPropertyJson);
        using var document = System.Text.Json.JsonDocument.Parse(stream);

        foreach (var element in document.RootElement.EnumerateArray())
        {
            if (!element.TryGetProperty("devicePath", out var devicePathProperty) ||
                devicePathProperty.ValueKind != System.Text.Json.JsonValueKind.String)
            {
                continue;
            }

            var devicePath = devicePathProperty.GetString();
            if (string.IsNullOrWhiteSpace(devicePath))
            {
                continue;
            }

            var displayName = element.TryGetProperty("printModel", out var modelProperty) && modelProperty.ValueKind == System.Text.Json.JsonValueKind.String
                ? modelProperty.GetString() ?? "USB Printer"
                : "USB Printer";

            yield return new PrinterEndpoint
            {
                Id = CreateTargetId("vendor-usb", devicePath),
                TargetId = CreateTargetId("vendor-usb", devicePath),
                DisplayName = displayName,
                DevicePath = devicePath,
                QueueName = null,
                ChannelKind = "vendor-usb",
                Identity = devicePath,
                Capabilities = CreateVendorUsbCapabilities(),
                Status = new PrintTargetStatus
                {
                    State = "unknown",
                    Message = "等待 USB 探测。"
                },
                DriverName = "USB Direct",
                IsAvailable = false,
                StatusMessage = "等待 USB 探测。"
            };
        }
    }

    private static IEnumerable<PrinterEndpoint> ReadWindowsQueueTargets()
    {
        string? defaultPrinterName = null;
        try
        {
            var settings = new PrinterSettings();
            defaultPrinterName = settings.IsDefaultPrinter ? settings.PrinterName : null;
        }
        catch
        {
            // Queue enumeration below will expose any available details.
        }

        foreach (var printerName in PrinterSettings.InstalledPrinters.Cast<string>().OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
        {
            var isDefault = string.Equals(printerName, defaultPrinterName, StringComparison.OrdinalIgnoreCase);
            var settings = new PrinterSettings { PrinterName = printerName };
            var isValid = settings.IsValid;
            var message = isValid
                ? "系统打印队列可用 · 位图输出已启用"
                : "系统打印队列不可用";

            yield return new PrinterEndpoint
            {
                Id = CreateTargetId("windows-queue", printerName),
                TargetId = CreateTargetId("windows-queue", printerName),
                DisplayName = isDefault ? $"{printerName}（默认）" : printerName,
                DevicePath = null,
                QueueName = printerName,
                ChannelKind = "windows-queue",
                Identity = printerName,
                Capabilities = CreateWindowsQueueCapabilities(),
                Status = new PrintTargetStatus
                {
                    State = isValid ? "available" : "unavailable",
                    Message = message,
                    Detail = printerName
                },
                DriverName = "Windows print queue",
                IsAvailable = isValid,
                StatusMessage = message
            };
        }
    }

    private static IEnumerable<PrinterEndpoint> ReadCandidatesFromPrinterRegistry()
    {
        using var printersKey = Registry.LocalMachine.OpenSubKey(PrintersRegistryKey);
        if (printersKey is null)
        {
            yield break;
        }

        foreach (var printerName in printersKey.GetSubKeyNames())
        {
            using var driverDataKey = printersKey.OpenSubKey($@"{printerName}\PrinterDriverData");
            var devicePath = driverDataKey?.GetValue("DevicePath") as string;
            if (string.IsNullOrWhiteSpace(devicePath))
            {
                continue;
            }

            yield return new PrinterEndpoint
            {
                Id = CreateTargetId("vendor-usb", devicePath),
                TargetId = CreateTargetId("vendor-usb", devicePath),
                DisplayName = printerName,
                DevicePath = devicePath,
                QueueName = printerName,
                ChannelKind = "vendor-usb",
                Identity = devicePath,
                Capabilities = CreateVendorUsbCapabilities(),
                Status = new PrintTargetStatus
                {
                    State = "unknown",
                    Message = "等待 USB 探测。",
                    Detail = printerName
                },
                DriverName = "Windows printer driver",
                IsAvailable = false,
                StatusMessage = "等待 USB 探测。"
            };
        }
    }

    private static PrintTargetCapabilities CreateVendorUsbCapabilities()
    {
        return new PrintTargetCapabilities
        {
            OutputFormats = ["tspl"],
            Dpi = [203],
            PaperKinds = ["label"],
            SupportsRawTspl = true,
            SupportsBitmap = false,
            SupportsPdf = false,
            SupportsCalibration = true
        };
    }

    private static PrintTargetCapabilities CreateWindowsQueueCapabilities()
    {
        return new PrintTargetCapabilities
        {
            OutputFormats = ["bitmap", "pdf"],
            Dpi = [],
            PaperKinds = ["label", "page"],
            SupportsRawTspl = false,
            SupportsBitmap = true,
            SupportsPdf = true,
            SupportsCalibration = true
        };
    }

    private static PrinterEndpoint WithStatus(PrinterEndpoint printer, bool isAvailable, string state, string message, string? detail = null)
    {
        return new PrinterEndpoint
        {
            Id = printer.Id,
            TargetId = printer.TargetId,
            DisplayName = printer.DisplayName,
            DevicePath = printer.DevicePath,
            QueueName = printer.QueueName,
            ChannelKind = printer.ChannelKind,
            Identity = printer.Identity,
            Capabilities = printer.Capabilities,
            Status = new PrintTargetStatus
            {
                State = state,
                Message = message,
                Detail = detail ?? printer.Status.Detail
            },
            DriverName = printer.DriverName,
            IsAvailable = isAvailable,
            StatusMessage = message
        };
    }

    private static string CreateTargetId(string channelKind, string identity)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant()[..16];
        return $"{channelKind}:{hash}";
    }
}

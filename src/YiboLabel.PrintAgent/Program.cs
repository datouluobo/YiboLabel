using YiboLabel.PrintCore;
using System.Text.Json;

if (args.Length >= 2 && string.Equals(args[0], "diagnose", StringComparison.OrdinalIgnoreCase))
{
    var vendorDllDirectory = args.Length >= 3 ? args[2] : null;
    var report = VendorDllPrinterChannel.Probe(args[1], vendorDllDirectory);
    Console.WriteLine(JsonSerializer.Serialize(report));
    return report.IsAvailable ? 0 : 1;
}

if (args.Length >= 2 && string.Equals(args[0], "probe", StringComparison.OrdinalIgnoreCase))
{
    var vendorDllDirectory = args.Length >= 3 ? args[2] : null;
    var report = VendorDllPrinterChannel.Probe(args[1], vendorDllDirectory);
    var failedStep = report.Steps.FirstOrDefault(step => string.Equals(step.Status, "failed", StringComparison.OrdinalIgnoreCase));
    var message = failedStep is null ? report.Message : $"{failedStep.Message} {failedStep.Detail}".Trim();
    (report.IsAvailable ? Console.Out : Console.Error).WriteLine(message);
    return report.IsAvailable ? 0 : 1;
}

if (args.Length < 3 || !string.Equals(args[0], "print-file", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Usage: YiboLabel.PrintAgent diagnose <device-path> [vendor-dll-directory] | probe <device-path> [vendor-dll-directory] | print-file <tspl-path> <device-path> [vendor-dll-directory]");
    return 2;
}

var tsplPath = args[1];
var devicePath = args[2];
var printVendorDllDirectory = args.Length >= 4 ? args[3] : null;

if (!File.Exists(tsplPath))
{
    Console.Error.WriteLine($"TSPL file not found: {tsplPath}");
    return 3;
}

try
{
    var payload = await File.ReadAllBytesAsync(tsplPath);
    using var channel = VendorDllPrinterChannel.Open(devicePath, printVendorDllDirectory);
    channel.SendRaw(payload);
    Console.WriteLine("payload-send: passed. Print agent sent payload successfully.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"payload-send: failed. {ex.GetType().Name}: {ex.Message}");
    return 1;
}

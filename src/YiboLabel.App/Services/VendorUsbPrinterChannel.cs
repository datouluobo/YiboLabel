using YiboLabel.App.Models;

namespace YiboLabel.App.Services;

public sealed class VendorUsbPrinterChannel
{
    private const string VendorDllFileName = "DPrintCore.dll";
    private readonly PrintAgentClient printAgentClient;

    public VendorUsbPrinterChannel(PrintAgentClient printAgentClient)
    {
        this.printAgentClient = printAgentClient;
    }

    public string VendorConfigPath => PrinterDiscoveryService.GetVendorPrinterPropertyJsonPath();

    public string VendorDllDirectory => ResolveVendorDllDirectory();

    public string VendorDllPath => Path.Combine(VendorDllDirectory, VendorDllFileName);

    public async Task<PrintResult> PrintLabel(LabelDocument document, PrinterEndpoint target, CancellationToken cancellationToken)
    {
        EnsureVendorUsbTarget(target);
        var devicePath = target.DevicePath;
        if (string.IsNullOrWhiteSpace(devicePath))
        {
            throw new InvalidOperationException($"打印目标“{target.DisplayName}”缺少厂商 USB devicePath。");
        }

        try
        {
            var result = await printAgentClient.PrintAsync(document, target, VendorDllDirectory, cancellationToken);
            return new PrintResult
            {
                PrintTargetId = target.TargetId,
                ChannelKind = target.ChannelKind,
                DisplayName = target.DisplayName,
                DevicePath = result.DevicePath,
                Copies = result.Copies,
                TsplPath = result.TsplPath,
                OutputKind = result.OutputKind,
                OutputFormat = result.OutputFormat,
                AgentOutput = result.AgentOutput
            };
        }
        catch (Exception ex)
        {
            var diagnosticSteps = await DiagnoseAsync(devicePath, cancellationToken);
            var failedStep = diagnosticSteps.FirstOrDefault(step => string.Equals(step.Status, "failed", StringComparison.OrdinalIgnoreCase));
            var failure = failedStep is null
                ? ex.Message
                : $"{failedStep.Stage}: {failedStep.Message} {failedStep.Detail}".Trim();
            throw new InvalidOperationException($"HB-Q2 专用通道打印失败。{failure}", ex);
        }
    }

    public async Task<PrinterProbeResult> ProbeAsync(PrinterEndpoint target, CancellationToken cancellationToken)
    {
        EnsureVendorUsbTarget(target);
        if (string.IsNullOrWhiteSpace(target.DevicePath))
        {
            return new PrinterProbeResult(false, "缺少厂商 USB devicePath。");
        }

        var report = await printAgentClient.DiagnoseAsync(target.DevicePath, VendorDllDirectory, cancellationToken);
        var failedStep = report.Steps.FirstOrDefault(step => string.Equals(step.Status, "failed", StringComparison.OrdinalIgnoreCase));
        if (failedStep is not null)
        {
            return new PrinterProbeResult(false, $"{failedStep.Message} {failedStep.Detail}".Trim());
        }

        return new PrinterProbeResult(report.IsAvailable, report.Message);
    }

    public async Task<List<PrintDiagnosticStep>> DiagnoseAsync(string devicePath, CancellationToken cancellationToken)
    {
        var preflightSteps = CreatePreflightSteps(devicePath);
        if (preflightSteps.Any(step => string.Equals(step.Status, "failed", StringComparison.OrdinalIgnoreCase)))
        {
            return preflightSteps;
        }

        var report = await printAgentClient.DiagnoseAsync(devicePath, VendorDllDirectory, cancellationToken);
        var agentSteps = report.Steps.Select(step => new PrintDiagnosticStep
        {
            Stage = step.Stage,
            Status = step.Status,
            Message = step.Message,
            Detail = step.Detail
        });

        return MergeDiagnosticSteps(preflightSteps, agentSteps);
    }

    internal static string ResolveVendorDllDirectory()
    {
        return ResolveVendorDllDirectory(GetVendorDllDirectoryCandidates());
    }

    internal static string ResolveVendorDllDirectory(IEnumerable<string?> candidates)
    {
        var normalizedCandidates = candidates
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate))
            .Select(candidate => candidate!.Trim().Trim('"'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return normalizedCandidates.FirstOrDefault(candidate => File.Exists(Path.Combine(candidate, VendorDllFileName)))
            ?? normalizedCandidates.FirstOrDefault(Directory.Exists)
            ?? @"C:\Program Files (x86)\Dlabel";
    }

    private static IEnumerable<string?> GetVendorDllDirectoryCandidates()
    {
        yield return Environment.GetEnvironmentVariable("YIBOLABEL_DLABEL_DIR");
        yield return Environment.GetEnvironmentVariable("DLABEL_HOME");
        yield return @"C:\Program Files (x86)\Dlabel";
        yield return @"C:\Program Files\Dlabel";
    }

    private List<PrintDiagnosticStep> CreatePreflightSteps(string devicePath)
    {
        var dllDirectory = VendorDllDirectory;
        var dllPath = VendorDllPath;
        return
        [
            new PrintDiagnosticStep
            {
                Stage = "device-path",
                Status = string.IsNullOrWhiteSpace(devicePath) ? "failed" : "passed",
                Message = string.IsNullOrWhiteSpace(devicePath) ? "缺少 USB devicePath。" : "已发现 USB devicePath。",
                Detail = devicePath
            },
            new PrintDiagnosticStep
            {
                Stage = "vendor-dll-directory",
                Status = Directory.Exists(dllDirectory) ? "passed" : "failed",
                Message = Directory.Exists(dllDirectory) ? "厂商 DLL 目录存在。" : "厂商 DLL 目录不存在。",
                Detail = dllDirectory
            },
            new PrintDiagnosticStep
            {
                Stage = "vendor-dll-file",
                Status = File.Exists(dllPath) ? "passed" : "failed",
                Message = File.Exists(dllPath) ? "DPrintCore.dll 存在。" : "DPrintCore.dll 不存在。",
                Detail = dllPath
            }
        ];
    }

    private static List<PrintDiagnosticStep> MergeDiagnosticSteps(
        List<PrintDiagnosticStep> preflightSteps,
        IEnumerable<PrintDiagnosticStep> agentSteps)
    {
        var merged = preflightSteps.ToList();
        foreach (var step in agentSteps)
        {
            var existingIndex = merged.FindIndex(existing => string.Equals(existing.Stage, step.Stage, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0)
            {
                merged[existingIndex] = step;
                continue;
            }

            merged.Add(step);
        }

        return merged;
    }

    private static void EnsureVendorUsbTarget(PrinterEndpoint target)
    {
        if (target.ChannelKind != "vendor-usb")
        {
            throw new InvalidOperationException($"Print target is not a vendor USB channel: {target.DisplayName}");
        }
    }
}

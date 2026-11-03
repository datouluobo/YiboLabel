using System.Diagnostics;
using System.Text;
using System.Text.Json;
using YiboLabel.App.Models;

namespace YiboLabel.App.Services;

public sealed class PrintAgentClient
{
    private readonly LabelPrintOutputRenderer outputRenderer;
    private readonly TemplateStore templateStore;

    public PrintAgentClient(LabelPrintOutputRenderer outputRenderer, TemplateStore templateStore)
    {
        this.outputRenderer = outputRenderer;
        this.templateStore = templateStore;
    }

    public async Task<PrintResult> PrintAsync(LabelDocument document, PrinterEndpoint target, string? vendorDllDirectory, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(target.DevicePath))
        {
            throw new InvalidOperationException($"Print target is missing USB device path: {target.DisplayName}");
        }

        var jobDirectory = Path.Combine(templateStore.RootDirectory, "jobs");
        Directory.CreateDirectory(jobDirectory);

        var tsplPath = Path.Combine(jobDirectory, $"job-{DateTimeOffset.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.tspl");
        using var output = outputRenderer.Render(document, target);
        if (output is not TsplOutput tsplOutput)
        {
            throw new InvalidOperationException($"Print target requires TSPL output but resolved {output.Format}: {target.DisplayName}");
        }

        await File.WriteAllBytesAsync(tsplPath, tsplOutput.Payload, cancellationToken);

        var agentLaunch = ResolveAgentLaunch();
        var startInfo = new ProcessStartInfo
        {
            FileName = agentLaunch.FileName,
            Arguments = agentLaunch.BuildArguments(tsplPath, target.DevicePath, vendorDllDirectory),
            WorkingDirectory = agentLaunch.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start print agent.");
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        await process.WaitForExitAsync(cancellationToken);

        var combinedOutput = new StringBuilder();
        combinedOutput.AppendLine((await outputTask).Trim());

        var error = (await errorTask).Trim();
        if (!string.IsNullOrWhiteSpace(error))
        {
            combinedOutput.AppendLine(error);
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Print agent failed with code {process.ExitCode}:{Environment.NewLine}{combinedOutput.ToString().Trim()}");
        }

        return new PrintResult
        {
            PrintTargetId = target.TargetId,
            ChannelKind = target.ChannelKind,
            DisplayName = target.DisplayName,
            DevicePath = target.DevicePath,
            Copies = document.Copies,
            TsplPath = tsplPath,
            OutputKind = output.Kind,
            OutputFormat = output.Format,
            AgentOutput = combinedOutput.ToString().Trim()
        };
    }

    public async Task<PrinterProbeResult> ProbeAsync(string devicePath, string? vendorDllDirectory, CancellationToken cancellationToken)
    {
        try
        {
            var agentLaunch = ResolveAgentLaunch();
            var startInfo = new ProcessStartInfo
            {
                FileName = agentLaunch.FileName,
                Arguments = agentLaunch.BuildProbeArguments(devicePath, vendorDllDirectory),
                WorkingDirectory = agentLaunch.WorkingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start print agent.");
            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            var output = (await outputTask).Trim();
            var error = (await errorTask).Trim();
            var message = string.IsNullOrWhiteSpace(error) ? output : error;
            return new PrinterProbeResult(process.ExitCode == 0, string.IsNullOrWhiteSpace(message) ? "打印机无响应。" : message);
        }
        catch (Exception ex)
        {
            return new PrinterProbeResult(false, ex.Message);
        }
    }

    public async Task<PrinterProbeReport> DiagnoseAsync(string devicePath, string? vendorDllDirectory, CancellationToken cancellationToken)
    {
        try
        {
            var agentLaunch = ResolveAgentLaunch();
            var startInfo = new ProcessStartInfo
            {
                FileName = agentLaunch.FileName,
                Arguments = agentLaunch.BuildDiagnoseArguments(devicePath, vendorDllDirectory),
                WorkingDirectory = agentLaunch.WorkingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start print agent.");
            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            var output = (await outputTask).Trim();
            var error = (await errorTask).Trim();
            if (string.IsNullOrWhiteSpace(output))
            {
                return PrinterProbeReport.Failed("print-agent", string.IsNullOrWhiteSpace(error) ? "打印代理没有返回诊断结果。" : error);
            }

            var report = JsonSerializer.Deserialize<PrinterProbeReport>(output, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return report ?? PrinterProbeReport.Failed("print-agent", "打印代理诊断结果无法解析。");
        }
        catch (Exception ex)
        {
            return PrinterProbeReport.Failed("print-agent", ex.Message);
        }
    }

    private static AgentLaunch ResolveAgentLaunch()
    {
        var packagedX86Exe = Path.Combine(AppContext.BaseDirectory, "print-agent-x86", "YiboLabel.PrintAgent.exe");
        if (File.Exists(packagedX86Exe))
        {
            return new AgentLaunch(packagedX86Exe, Path.GetDirectoryName(packagedX86Exe) ?? AppContext.BaseDirectory);
        }

        var directExe = Path.Combine(AppContext.BaseDirectory, "YiboLabel.PrintAgent.exe");
        if (File.Exists(directExe))
        {
            return new AgentLaunch(directExe, Path.GetDirectoryName(directExe) ?? AppContext.BaseDirectory);
        }

        foreach (var repoExe in ResolveRepoAgentCandidates("YiboLabel.PrintAgent.exe"))
        {
            if (File.Exists(repoExe))
            {
                return new AgentLaunch(repoExe, Path.GetDirectoryName(repoExe) ?? AppContext.BaseDirectory);
            }
        }

        var x86Dotnet = @"C:\Program Files (x86)\dotnet\dotnet.exe";
        foreach (var repoDll in ResolveRepoAgentCandidates("YiboLabel.PrintAgent.dll"))
        {
            if (File.Exists(repoDll) && File.Exists(x86Dotnet))
            {
                return new AgentLaunch(x86Dotnet, Path.GetDirectoryName(repoDll) ?? AppContext.BaseDirectory, repoDll);
            }
        }

        throw new FileNotFoundException("未找到打印代理，请先构建 YiboLabel.PrintAgent。");
    }

    private static IEnumerable<string> ResolveRepoAgentCandidates(string fileName)
    {
        var projectDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "YiboLabel.PrintAgent"));
        yield return Path.Combine(projectDirectory, "bin", "Debug", "net10.0-windows", fileName);
        yield return Path.Combine(projectDirectory, "bin", "x86", "Debug", "net10.0-windows", fileName);
        yield return Path.Combine(projectDirectory, "bin", "Release", "net10.0-windows", fileName);
        yield return Path.Combine(projectDirectory, "bin", "x86", "Release", "net10.0-windows", fileName);
    }

    private sealed record AgentLaunch(string FileName, string WorkingDirectory, string? ManagedAssemblyPath = null)
    {
        public string BuildArguments(string tsplPath, string devicePath, string? vendorDllDirectory)
        {
            return ManagedAssemblyPath is null
                ? $"print-file \"{tsplPath}\" \"{devicePath}\"{FormatOptionalArgument(vendorDllDirectory)}"
                : $"\"{ManagedAssemblyPath}\" print-file \"{tsplPath}\" \"{devicePath}\"{FormatOptionalArgument(vendorDllDirectory)}";
        }

        public string BuildProbeArguments(string devicePath, string? vendorDllDirectory)
        {
            return ManagedAssemblyPath is null
                ? $"probe \"{devicePath}\"{FormatOptionalArgument(vendorDllDirectory)}"
                : $"\"{ManagedAssemblyPath}\" probe \"{devicePath}\"{FormatOptionalArgument(vendorDllDirectory)}";
        }

        public string BuildDiagnoseArguments(string devicePath, string? vendorDllDirectory)
        {
            return ManagedAssemblyPath is null
                ? $"diagnose \"{devicePath}\"{FormatOptionalArgument(vendorDllDirectory)}"
                : $"\"{ManagedAssemblyPath}\" diagnose \"{devicePath}\"{FormatOptionalArgument(vendorDllDirectory)}";
        }

        private static string FormatOptionalArgument(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : $" \"{value}\"";
        }
    }
}

public sealed record PrinterProbeResult(bool IsAvailable, string Message);

public sealed class PrinterProbeReport
{
    public bool IsAvailable { get; init; }

    public string Message { get; init; } = "状态未知";

    public List<PrinterProbeStep> Steps { get; init; } = [];

    public static PrinterProbeReport Failed(string stage, string message)
    {
        return new PrinterProbeReport
        {
            IsAvailable = false,
            Message = message,
            Steps =
            [
                new PrinterProbeStep
                {
                    Stage = stage,
                    Status = "failed",
                    Message = message
                }
            ]
        };
    }
}

public sealed class PrinterProbeStep
{
    public required string Stage { get; init; }

    public required string Status { get; init; }

    public required string Message { get; init; }

    public string? Detail { get; init; }
}

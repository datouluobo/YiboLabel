using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YiboLabel.App.Models;

namespace YiboLabel.App.Services;

public sealed class PrinterCalibrationStore
{
    private const int CurrentSchemaVersion = 1;

    private readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly TemplateStore templateStore;

    public PrinterCalibrationStore(TemplateStore templateStore)
    {
        this.templateStore = templateStore;
        Directory.CreateDirectory(CalibrationDirectory);
    }

    public string RootDirectory => templateStore.RootDirectory;

    public string CalibrationDirectory => Path.Combine(RootDirectory, "printer-calibrations");

    public async Task<IReadOnlyList<PrinterCalibrationRecord>> ListAsync(string printTargetId, string? legacyDevicePath, CancellationToken cancellationToken)
    {
        var records = new List<PrinterCalibrationRecord>();
        await AddRecordsFromDirectoryAsync(records, GetTargetDirectory(printTargetId), printTargetId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(legacyDevicePath))
        {
            await AddRecordsFromDirectoryAsync(records, GetLegacyDeviceDirectory(legacyDevicePath), printTargetId, cancellationToken);
        }

        return records
            .GroupBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(item => string.Equals(item.PrintTargetId, printTargetId, StringComparison.OrdinalIgnoreCase)).First())
            .OrderByDescending(item => item.IsDefault)
            .ThenByDescending(item => item.UpdatedAt)
            .ThenBy(item => item.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<PrinterCalibrationRecord> SaveAsync(SavePrinterCalibrationRequest request, CancellationToken cancellationToken)
    {
        var calibrationId = string.IsNullOrWhiteSpace(request.Id) ? CreateCalibrationId() : request.Id.Trim();
        var printTargetId = request.PrintTargetId.Trim();
        var existingRecords = (await ListAsync(printTargetId, request.DevicePath, cancellationToken)).ToList();
        var markAsDefault = request.IsDefault || existingRecords.Count == 0;

        if (markAsDefault)
        {
            foreach (var existing in existingRecords.Where(item => item.IsDefault && item.Id != calibrationId))
            {
                var demoted = new PrinterCalibrationRecord
                {
                    SchemaVersion = existing.SchemaVersion,
                    Id = existing.Id,
                    DevicePath = existing.DevicePath,
                    PrintTargetId = printTargetId,
                    PrinterName = existing.PrinterName,
                    IsDefault = false,
                    State = existing.State,
                    Label = existing.Label,
                    PrintOffsetXMm = existing.PrintOffsetXMm,
                    PrintOffsetYMm = existing.PrintOffsetYMm,
                    PrintRotation = existing.PrintRotation,
                    Darkness = existing.Darkness,
                    PrintInvert = existing.PrintInvert,
                    UpdatedAt = existing.UpdatedAt,
                };

                await SaveRecordAsync(demoted, cancellationToken);
            }
        }

        var record = new PrinterCalibrationRecord
        {
            SchemaVersion = CurrentSchemaVersion,
            Id = calibrationId,
            DevicePath = request.DevicePath,
            PrintTargetId = printTargetId,
            PrinterName = request.PrinterName.Trim(),
            IsDefault = markAsDefault,
            State = request.State.Trim(),
            Label = request.Label.Trim(),
            PrintOffsetXMm = request.PrintOffsetXMm,
            PrintOffsetYMm = request.PrintOffsetYMm,
            PrintRotation = request.PrintRotation,
            Darkness = request.Darkness,
            PrintInvert = request.PrintInvert,
            UpdatedAt = DateTimeOffset.Now,
        };

        await SaveRecordAsync(record, cancellationToken);
        return record;
    }

    public Task<bool> DeleteAsync(string printTargetId, string? legacyDevicePath, string calibrationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var deleted = false;
        var targetPath = GetCalibrationPath(printTargetId, calibrationId);
        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
            deleted = true;
        }

        if (!string.IsNullOrWhiteSpace(legacyDevicePath))
        {
            var legacyPath = GetLegacyCalibrationPath(legacyDevicePath, calibrationId);
            if (File.Exists(legacyPath))
            {
                File.Delete(legacyPath);
                deleted = true;
            }
        }

        return Task.FromResult(deleted);
    }

    private async Task AddRecordsFromDirectoryAsync(List<PrinterCalibrationRecord> records, string printerDirectory, string fallbackPrintTargetId, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(printerDirectory))
        {
            return;
        }

        foreach (var filePath in Directory.GetFiles(printerDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            var payload = await File.ReadAllTextAsync(filePath, cancellationToken);
            var record = JsonSerializer.Deserialize<PrinterCalibrationRecord>(payload, serializerOptions);
            if (record is null || record.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidOperationException($"Unsupported printer calibration schema in {filePath}.");
            }

            records.Add(WithPrintTargetId(record, fallbackPrintTargetId));
        }
    }

    private static PrinterCalibrationRecord WithPrintTargetId(PrinterCalibrationRecord record, string fallbackPrintTargetId)
    {
        if (!string.IsNullOrWhiteSpace(record.PrintTargetId))
        {
            return record;
        }

        return new PrinterCalibrationRecord
        {
            SchemaVersion = record.SchemaVersion,
            Id = record.Id,
            DevicePath = record.DevicePath,
            PrintTargetId = fallbackPrintTargetId,
            PrinterName = record.PrinterName,
            IsDefault = record.IsDefault,
            State = record.State,
            Label = record.Label,
            PrintOffsetXMm = record.PrintOffsetXMm,
            PrintOffsetYMm = record.PrintOffsetYMm,
            PrintRotation = record.PrintRotation,
            Darkness = record.Darkness,
            PrintInvert = record.PrintInvert,
            UpdatedAt = record.UpdatedAt
        };
    }

    private string GetTargetDirectory(string printTargetId)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(printTargetId))).ToLowerInvariant();
        return Path.Combine(CalibrationDirectory, hash);
    }

    private string GetLegacyDeviceDirectory(string devicePath)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(devicePath))).ToLowerInvariant();
        return Path.Combine(CalibrationDirectory, hash);
    }

    private string GetCalibrationPath(string printTargetId, string calibrationId) => Path.Combine(GetTargetDirectory(printTargetId), $"{calibrationId}.json");

    private string GetLegacyCalibrationPath(string devicePath, string calibrationId) => Path.Combine(GetLegacyDeviceDirectory(devicePath), $"{calibrationId}.json");

    private static string CreateCalibrationId() => $"calibration-{DateTimeOffset.Now:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";

    private async Task SaveRecordAsync(PrinterCalibrationRecord record, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(record, serializerOptions);
        var printTargetId = record.PrintTargetId ?? throw new InvalidOperationException("Printer calibration target id is required.");
        var targetPath = GetCalibrationPath(printTargetId, record.Id);
        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        await File.WriteAllTextAsync(tempPath, payload, cancellationToken);
        File.Move(tempPath, targetPath, true);
    }
}

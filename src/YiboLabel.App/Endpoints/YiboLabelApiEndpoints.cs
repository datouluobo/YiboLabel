using System.Reflection;
using YiboLabel.App.Models;
using YiboLabel.App.Services;

namespace YiboLabel.App.Endpoints;

internal static class YiboLabelApiEndpoints
{
    public static IEndpointRouteBuilder MapYiboLabelApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/app-state", async (PrinterDiscoveryService discoveryService, VendorUsbPrinterChannel vendorUsbPrinterChannel, CancellationToken cancellationToken) =>
        {
            return Results.Ok(new
            {
                appName = "YiboLabel",
                appVersion = GetAppVersion(),
                printers = await discoveryService.GetKnownPrintersAsync(vendorUsbPrinterChannel, cancellationToken),
                defaultWidthMm = 40,
                defaultHeightMm = 30,
                dpi = 203
            });
        });

        app.MapGet("/api/printers", async (PrinterDiscoveryService discoveryService, VendorUsbPrinterChannel vendorUsbPrinterChannel, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await discoveryService.GetKnownPrintersAsync(vendorUsbPrinterChannel, cancellationToken));
        });

        app.MapGet("/api/print-diagnostics", async (PrintDiagnosticsService diagnosticsService, VendorUsbPrinterChannel vendorUsbPrinterChannel, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await diagnosticsService.InspectAsync(vendorUsbPrinterChannel, cancellationToken));
        });

        MapDataManagementEndpoints(app);
        MapTemplateEndpoints(app);
        MapDocumentSpecPresetEndpoints(app);
        MapLexiconEndpoints(app);
        MapPrinterCalibrationEndpoints(app);
        MapPrintEndpoints(app);

        return app;
    }

    private static void MapDataManagementEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/data-management/directory", (DataManagementService dataManagementService) =>
        {
            return Results.Ok(dataManagementService.GetDataDirectoryInfo());
        });

        app.MapPost("/api/data-management/backup", async (DataManagementService dataManagementService, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await dataManagementService.CreateBackupAsync(null, cancellationToken));
        });

        app.MapPost("/api/data-management/restore", async (HttpRequest request, DataManagementService dataManagementService, CancellationToken cancellationToken) =>
        {
            if (!request.HasFormContentType)
            {
                return Results.BadRequest(new { error = "请选择一个 YiboLabel 备份文件。" });
            }

            var form = await request.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("backup");
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { error = "备份文件为空。" });
            }

            await using var stream = file.OpenReadStream();
            return Results.Ok(await dataManagementService.RestoreBackupAsync(stream, file.FileName, cancellationToken));
        });

        app.MapPost("/api/data-management/open-directory", (DataManagementService dataManagementService) =>
        {
            dataManagementService.OpenDataDirectory();
            return Results.Ok(new { opened = true });
        });
    }

    private static void MapTemplateEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/templates", async (string? q, string? sort, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await templateStore.ListAsync(q, sort, cancellationToken));
        });

        app.MapGet("/api/templates/{id}", async (string id, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            var template = await templateStore.GetAsync(id, cancellationToken);
            return template is null ? Results.NotFound() : Results.Ok(template);
        });

        app.MapPost("/api/templates", async (SaveTemplateRequest request, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            var validationError = ValidateTemplateRequest(request);
            if (validationError is not null)
            {
                return Results.BadRequest(new { error = validationError });
            }

            var saved = await templateStore.CreateAsync(request, cancellationToken);
            return Results.Ok(saved);
        });

        app.MapPut("/api/templates/{id}", async (string id, SaveTemplateRequest request, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            var validationError = ValidateTemplateRequest(request);
            if (validationError is not null)
            {
                return Results.BadRequest(new { error = validationError });
            }

            var saved = await templateStore.SaveAsync(id, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapPatch("/api/templates/{id}/name", async (string id, RenameTemplateRequest request, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Template name is required." });
            }

            var saved = await templateStore.RenameAsync(id, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapPost("/api/templates/{id}/duplicate", async (string id, DuplicateTemplateRequest request, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            var duplicate = await templateStore.DuplicateAsync(id, request.Name, cancellationToken);
            return duplicate is null ? Results.NotFound() : Results.Ok(duplicate);
        });

        app.MapPost("/api/templates/{id}/move", async (string id, MoveTemplateRequest request, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.AnchorId) ||
                (request.Placement is not "before" && request.Placement is not "after"))
            {
                return Results.BadRequest(new { error = "Valid template move request is required." });
            }

            var moved = await templateStore.MoveAsync(id, request, cancellationToken);
            return moved is null ? Results.NotFound() : Results.Ok(moved);
        });

        app.MapDelete("/api/templates/{id}", async (string id, TemplateStore templateStore, CancellationToken cancellationToken) =>
        {
            var deleted = await templateStore.DeleteAsync(id, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });
    }

    private static void MapDocumentSpecPresetEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/document-spec-presets", async (bool includeHidden, DocumentSpecPresetStore presetStore, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await presetStore.ListAsync(includeHidden, cancellationToken));
        });

        app.MapPost("/api/document-spec-presets", async (SaveDocumentSpecPresetRequest request, DocumentSpecPresetStore presetStore, CancellationToken cancellationToken) =>
        {
            var validationError = ValidateDocumentSpecPresetRequest(request);
            if (validationError is not null)
            {
                return Results.BadRequest(new { error = validationError });
            }

            return Results.Ok(await presetStore.CreateAsync(request, cancellationToken));
        });

        app.MapPut("/api/document-spec-presets/{id}", async (string id, UpdateDocumentSpecPresetRequest request, DocumentSpecPresetStore presetStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Spec preset name is required." });
            }

            var updated = await presetStore.UpdateMetadataAsync(id, request, cancellationToken);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        app.MapDelete("/api/document-spec-presets/{id}", async (string id, DocumentSpecPresetStore presetStore, CancellationToken cancellationToken) =>
        {
            var deleted = await presetStore.DeleteAsync(id, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });
    }

    private static void MapLexiconEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/lexicons", async (LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await lexiconStore.GetLibraryAsync(cancellationToken));
        });

        app.MapGet("/api/lexicon-groups", async (LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            return Results.Ok(await lexiconStore.ListGroupsAsync(cancellationToken));
        });

        app.MapGet("/api/lexicon-suggestions", async (string? groups, string? q, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            var groupIds = groups?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
            return Results.Ok(await lexiconStore.GetSuggestionsAsync(groupIds, q, cancellationToken));
        });

        app.MapPost("/api/lexicons", async (CreateLexiconRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Lexicon name is required." });
            }

            return Results.Ok(await lexiconStore.CreateLexiconAsync(request, cancellationToken));
        });

        app.MapPut("/api/lexicons/{lexiconId}", async (string lexiconId, UpdateLexiconRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Lexicon name is required." });
            }

            var saved = await lexiconStore.UpdateLexiconAsync(lexiconId, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapDelete("/api/lexicons/{lexiconId}", async (string lexiconId, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            var deleted = await lexiconStore.DeleteLexiconAsync(lexiconId, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        app.MapPost("/api/lexicons/{lexiconId}/groups", async (string lexiconId, CreateLexiconGroupRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Group name is required." });
            }

            var saved = await lexiconStore.CreateGroupAsync(lexiconId, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapPut("/api/lexicons/{lexiconId}/groups/{groupId}", async (string lexiconId, string groupId, UpdateLexiconGroupRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Group name is required." });
            }

            var saved = await lexiconStore.UpdateGroupAsync(lexiconId, groupId, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapDelete("/api/lexicons/{lexiconId}/groups/{groupId}", async (string lexiconId, string groupId, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            var deleted = await lexiconStore.DeleteGroupAsync(lexiconId, groupId, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        app.MapPost("/api/lexicons/{lexiconId}/groups/{groupId}/move", async (string lexiconId, string groupId, MoveLexiconItemRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.AnchorId) || (request.Placement is not "before" and not "after"))
            {
                return Results.BadRequest(new { error = "Move target is required." });
            }

            var moved = await lexiconStore.MoveGroupAsync(lexiconId, groupId, request, cancellationToken);
            return moved ? Results.Ok(new { moved = true }) : Results.NotFound();
        });

        app.MapPost("/api/lexicons/{lexiconId}/groups/{groupId}/entries", async (string lexiconId, string groupId, CreateLexiconEntryRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Text))
            {
                return Results.BadRequest(new { error = "Entry text is required." });
            }

            var saved = await lexiconStore.CreateEntryAsync(lexiconId, groupId, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapPut("/api/lexicons/{lexiconId}/groups/{groupId}/entries/{entryId}", async (string lexiconId, string groupId, string entryId, UpdateLexiconEntryRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Text))
            {
                return Results.BadRequest(new { error = "Entry text is required." });
            }

            var saved = await lexiconStore.UpdateEntryAsync(lexiconId, groupId, entryId, request, cancellationToken);
            return saved is null ? Results.NotFound() : Results.Ok(saved);
        });

        app.MapDelete("/api/lexicons/{lexiconId}/groups/{groupId}/entries/{entryId}", async (string lexiconId, string groupId, string entryId, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            var deleted = await lexiconStore.DeleteEntryAsync(lexiconId, groupId, entryId, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        app.MapPost("/api/lexicons/{lexiconId}/groups/{groupId}/entries/{entryId}/move", async (string lexiconId, string groupId, string entryId, MoveLexiconItemRequest request, LexiconStore lexiconStore, CancellationToken cancellationToken) =>
        {
            if (request.Placement is not "before" and not "after")
            {
                return Results.BadRequest(new { error = "Move target is required." });
            }

            var moved = await lexiconStore.MoveEntryAsync(lexiconId, groupId, entryId, request, cancellationToken);
            return moved ? Results.Ok(new { moved = true }) : Results.NotFound();
        });
    }

    private static void MapPrinterCalibrationEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/printer-calibrations", async (string? printTargetId, string? devicePath, PrinterCalibrationStore calibrationStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(printTargetId))
            {
                return Results.BadRequest(new { error = "Printer target id is required." });
            }

            return Results.Ok(await calibrationStore.ListAsync(printTargetId, devicePath, cancellationToken));
        });

        app.MapPut("/api/printer-calibrations", async (SavePrinterCalibrationRequest request, PrinterCalibrationStore calibrationStore, CancellationToken cancellationToken) =>
        {
            var validationError = ValidatePrinterCalibrationRequest(request);
            if (validationError is not null)
            {
                return Results.BadRequest(new { error = validationError });
            }

            return Results.Ok(await calibrationStore.SaveAsync(request, cancellationToken));
        });

        app.MapDelete("/api/printer-calibrations/{calibrationId}", async (string calibrationId, string? printTargetId, string? devicePath, PrinterCalibrationStore calibrationStore, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(printTargetId))
            {
                return Results.BadRequest(new { error = "Printer target id is required." });
            }

            var deleted = await calibrationStore.DeleteAsync(printTargetId, devicePath, calibrationId, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });
    }

    private static void MapPrintEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/print", async (PrintRequest request, PrinterDiscoveryService discoveryService, VendorUsbPrinterChannel vendorUsbPrinterChannel, WindowsQueuePrinterChannel windowsQueuePrinterChannel, CancellationToken cancellationToken) =>
        {
            var printers = await discoveryService.GetKnownPrintersAsync(vendorUsbPrinterChannel, cancellationToken);
            var selectedPrinter = ResolvePrintTarget(request, printers);

            if (selectedPrinter is null)
            {
                return Results.BadRequest(new { error = "No print target is available." });
            }

            if (!selectedPrinter.IsAvailable)
            {
                return Results.BadRequest(new { error = $"打印机“{selectedPrinter.DisplayName}”当前离线：{selectedPrinter.StatusMessage}" });
            }

            if (selectedPrinter.ChannelKind != "vendor-usb")
            {
                var windowsQueueResult = windowsQueuePrinterChannel.PrintLabel(request.Document, selectedPrinter);
                return Results.Ok(windowsQueueResult);
            }

            return Results.Ok(await vendorUsbPrinterChannel.PrintLabel(request.Document, selectedPrinter, cancellationToken));
        });

        app.MapPost("/api/print-targets/{targetId}/test-page", async (string targetId, PrinterDiscoveryService discoveryService, VendorUsbPrinterChannel vendorUsbPrinterChannel, WindowsQueuePrinterChannel windowsQueuePrinterChannel, CancellationToken cancellationToken) =>
        {
            var printers = await discoveryService.GetKnownPrintersAsync(vendorUsbPrinterChannel, cancellationToken);
            var selectedPrinter = printers.FirstOrDefault(printer =>
                string.Equals(printer.TargetId, targetId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(printer.Id, targetId, StringComparison.OrdinalIgnoreCase));

            if (selectedPrinter is null)
            {
                return Results.NotFound(new { error = "Print target was not found." });
            }

            if (!selectedPrinter.IsAvailable)
            {
                return Results.BadRequest(new { error = $"打印机“{selectedPrinter.DisplayName}”当前离线：{selectedPrinter.StatusMessage}" });
            }

            if (selectedPrinter.ChannelKind == "windows-queue")
            {
                return Results.Ok(windowsQueuePrinterChannel.PrintTestPage(selectedPrinter));
            }

            return Results.BadRequest(new { error = "当前专用 USB 通道测试页仍使用现有标签测试打印流程。" });
        });
    }

    private static PrinterEndpoint? ResolvePrintTarget(PrintRequest request, IReadOnlyList<PrinterEndpoint> printers)
    {
        var targetId = request.PrintTargetIdOverride ?? request.Document.PrintTargetId;
        if (!string.IsNullOrWhiteSpace(targetId))
        {
            var matchedTarget = printers.FirstOrDefault(printer =>
                string.Equals(printer.TargetId, targetId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(printer.Id, targetId, StringComparison.OrdinalIgnoreCase));
            if (matchedTarget is not null)
            {
                return matchedTarget;
            }
        }

        var devicePath = request.DevicePathOverride ?? request.Document.PrinterDevicePath;
        if (!string.IsNullOrWhiteSpace(devicePath))
        {
            var matchedLegacyDevice = printers.FirstOrDefault(printer =>
                !string.IsNullOrWhiteSpace(printer.DevicePath) &&
                string.Equals(printer.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase));
            if (matchedLegacyDevice is not null)
            {
                return matchedLegacyDevice;
            }
        }

        return printers.FirstOrDefault(printer => printer.ChannelKind == "vendor-usb") ?? printers.FirstOrDefault();
    }

    private static string? ValidateTemplateRequest(SaveTemplateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return "Template name is required.";
        }

        if (request.Document.Elements.Count == 0)
        {
            return "Template must include at least one element.";
        }

        return null;
    }

    private static string? ValidateDocumentSpecPresetRequest(SaveDocumentSpecPresetRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return "Spec preset name is required.";
        }

        if (request.WidthMm <= 0 || request.HeightMm <= 0)
        {
            return "Spec preset size must be greater than zero.";
        }

        if (request.GapMm < 0)
        {
            return "Spec preset gap cannot be negative.";
        }

        return null;
    }

    private static string? ValidatePrinterCalibrationRequest(SavePrinterCalibrationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DevicePath))
        {
            return "Printer device path is required.";
        }

        if (string.IsNullOrWhiteSpace(request.PrintTargetId))
        {
            return "Printer target id is required.";
        }

        if (string.IsNullOrWhiteSpace(request.PrinterName))
        {
            return "Printer name is required.";
        }

        if (string.IsNullOrWhiteSpace(request.State))
        {
            return "Calibration state is required.";
        }

        if (string.IsNullOrWhiteSpace(request.Label))
        {
            return "Calibration label is required.";
        }

        return null;
    }

    private static string GetAppVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        return assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "dev";
    }
}

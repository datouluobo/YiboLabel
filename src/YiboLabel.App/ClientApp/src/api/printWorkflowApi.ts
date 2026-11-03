import type {
  DocumentSpecPresetSummary,
  PrinterCalibrationRecord,
  SaveDocumentSpecPresetRequest,
  SavePrinterCalibrationRequest,
  UpdateDocumentSpecPresetRequest,
} from '../types'
import { deleteJson, fetchJson, postJson, putJson } from './http'

export function fetchDocumentSpecPresets(includeHidden = false) {
  return fetchJson<DocumentSpecPresetSummary[]>(`/api/document-spec-presets?includeHidden=${includeHidden ? 'true' : 'false'}`)
}

export function createDocumentSpecPreset(request: SaveDocumentSpecPresetRequest) {
  return postJson<DocumentSpecPresetSummary>('/api/document-spec-presets', request)
}

export function updateDocumentSpecPreset(id: string, request: UpdateDocumentSpecPresetRequest) {
  return putJson<DocumentSpecPresetSummary>(`/api/document-spec-presets/${id}`, request)
}

export function deleteDocumentSpecPreset(id: string) {
  return deleteJson(`/api/document-spec-presets/${id}`)
}

export function fetchPrinterCalibrations(printTargetId: string, devicePath?: string | null) {
  const query = new URLSearchParams({ printTargetId })
  if (devicePath) {
    query.set('devicePath', devicePath)
  }

  return fetchJson<PrinterCalibrationRecord[]>(`/api/printer-calibrations?${query.toString()}`)
}

export function savePrinterCalibration(request: SavePrinterCalibrationRequest) {
  return putJson<PrinterCalibrationRecord>('/api/printer-calibrations', request)
}

export function deletePrinterCalibration(printTargetId: string, calibrationId: string, devicePath?: string | null) {
  const query = new URLSearchParams({ printTargetId })
  if (devicePath) {
    query.set('devicePath', devicePath)
  }

  return deleteJson(`/api/printer-calibrations/${encodeURIComponent(calibrationId)}?${query.toString()}`)
}

export type ElementType = 'text' | 'barcode' | 'qrcode' | 'line' | 'rectangle' | 'image'

export interface PrinterEndpoint {
  id: string
  targetId: string
  displayName: string
  devicePath?: string | null
  queueName?: string | null
  channelKind: 'windows-queue' | 'vendor-usb'
  identity: string
  capabilities: PrintTargetCapabilities
  status: PrintTargetStatus
  driverName: string
  isAvailable: boolean
  statusMessage: string
}

export interface PrintTargetCapabilities {
  outputFormats: string[]
  dpi: number[]
  paperKinds: string[]
  supportsRawTspl: boolean
  supportsBitmap: boolean
  supportsPdf: boolean
  supportsCalibration: boolean
}

export interface PrintTargetStatus {
  state: string
  message: string
  detail?: string | null
}

export interface AppStateResponse {
  appName: string
  appVersion: string
  printers: PrinterEndpoint[]
  defaultWidthMm: number
  defaultHeightMm: number
  dpi: number
}

export interface LabelTemplateSummary {
  id: string
  name: string
  sortOrder: number
  createdAt: string
  updatedAt: string
  widthMm: number
  heightMm: number
  elementCount: number
}

export interface LabelTemplateRecord {
  id: string
  schemaVersion: number
  name: string
  sortOrder: number
  createdAt: string
  updatedAt: string
  document: LabelDocument
}

export interface DocumentSpecPresetSummary {
  id: string
  name: string
  widthMm: number
  heightMm: number
  gapMm: number
  notes?: string | null
  isHidden: boolean
  isArchived: boolean
  createdAt: string
  updatedAt: string
  referenceCount: number
}

export interface SaveDocumentSpecPresetRequest {
  name: string
  widthMm: number
  heightMm: number
  gapMm: number
  notes?: string | null
}

export interface UpdateDocumentSpecPresetRequest {
  name: string
  notes?: string | null
  isHidden: boolean
  isArchived: boolean
}

export interface LabelDocument {
  name: string
  widthMm: number
  heightMm: number
  sourceSpecId?: string | null
  sourceSpecName?: string | null
  printerDevicePath?: string | null
  printTargetId?: string | null
  copies: number
  darkness: number
  gapMm: number
  printRotation: number
  printInvert: boolean
  printOffsetXMm: number
  printOffsetYMm: number
  systemPrintPaperKind?: 'label' | 'a4' | 'letter'
  systemPrintMarginMm?: number
  systemPrintScaleMode?: 'actual' | 'fit' | 'fill'
  systemPrintOrientation?: 'auto' | 'portrait' | 'landscape'
  calibrationPrinterDevicePath?: string | null
  calibrationPrintTargetId?: string | null
  calibrationProfileId?: string | null
  printCalibrationState?: 'default' | 'calibrated' | 'unconfirmed' | 'unset'
  printCalibrationLabel?: string | null
  lastPrintCheckSignature?: string | null
  elements: LabelElement[]
}

export interface BaseElement {
  id: string
  type: ElementType
  name?: string
  x: number
  y: number
  width: number
  height: number
  rotation: number
  locked?: boolean
  hidden?: boolean
  zIndex?: number
}

export interface TextElement extends BaseElement {
  type: 'text'
  text: string
  fontSize: number
  fontFamily: string
  bold: boolean
  italic: boolean
  align: 'left' | 'center' | 'right'
}

export interface BarcodeElement extends BaseElement {
  type: 'barcode'
  value: string
  symbology: string
  showHumanReadable: boolean
  textPosition: 'bottom' | 'top'
  humanReadableFontSize: number
  humanReadableFontFamily: string
}

export interface QrCodeElement extends BaseElement {
  type: 'qrcode'
  value: string
  showHumanReadable: boolean
  textPosition: 'bottom' | 'top'
  humanReadableFontSize: number
  humanReadableFontFamily: string
}

export interface LineElement extends BaseElement {
  type: 'line'
  thickness: number
}

export interface RectangleElement extends BaseElement {
  type: 'rectangle'
  thickness: number
}

export interface ImageElement extends BaseElement {
  type: 'image'
  dataUrl: string
  invert: boolean
}

export type LabelElement =
  | TextElement
  | BarcodeElement
  | QrCodeElement
  | LineElement
  | RectangleElement
  | ImageElement

export interface SaveTemplateRequest {
  name: string
  document: LabelDocument
}

export interface RenameTemplateRequest {
  name: string
}

export interface DuplicateTemplateRequest {
  name?: string
}

export interface MoveTemplateRequest {
  anchorId: string
  placement: 'before' | 'after'
}

export interface PrintRequest {
  document: LabelDocument
  printTargetIdOverride?: string
  devicePathOverride?: string
}

export interface PrintResult {
  printTargetId: string
  channelKind: string
  displayName: string
  devicePath: string
  copies: number
  tsplPath: string
  outputKind: 'tspl' | 'bitmap' | 'pdf'
  outputFormat: string
  agentOutput: string
}

export interface PrinterCalibrationRecord {
  schemaVersion: number
  id: string
  devicePath: string
  printTargetId: string
  printerName: string
  isDefault: boolean
  state: 'default' | 'calibrated' | 'unconfirmed' | 'unset'
  label: string
  printOffsetXMm: number
  printOffsetYMm: number
  printRotation: number
  darkness: number
  printInvert: boolean
  updatedAt: string
}

export interface SavePrinterCalibrationRequest {
  id?: string | null
  devicePath: string
  printTargetId: string
  printerName: string
  isDefault?: boolean
  state: 'default' | 'calibrated' | 'unconfirmed' | 'unset'
  label: string
  printOffsetXMm: number
  printOffsetYMm: number
  printRotation: number
  darkness: number
  printInvert: boolean
}

export interface LexiconGroupSummary {
  id: string
  lexiconId: string
  lexiconName: string
  name: string
  entryCount: number
}

export interface LexiconLibrary {
  schemaVersion: number
  lexicons: Lexicon[]
}

export interface Lexicon {
  id: string
  name: string
  createdAt: string
  updatedAt: string
  groups: LexiconGroup[]
}

export interface LexiconGroup {
  id: string
  lexiconId: string
  name: string
  createdAt: string
  updatedAt: string
  entries: LexiconEntry[]
}

export interface LexiconEntry {
  id: string
  text: string
  createdAt: string
  updatedAt: string
}

export interface LexiconSuggestion {
  entryId: string
  text: string
  groupId: string
  groupName: string
  lexiconId: string
  lexiconName: string
}

export interface DataDirectoryInfo {
  path: string
}

export interface DataBackupResult {
  fileName: string
  path: string
  createdAt: string
}

export interface DataRestoreResult {
  restored: boolean
  sourceFileName: string
  preRestoreBackupPath: string
  preRestoreBackupFileName: string
}

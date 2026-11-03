export type LexiconActionSource = 'button' | 'drag-drop'

export type LexiconActionRecord = {
  kind: 'apply-entry'
  tabId: string
  elementId: string
  elementName: string
  groupId: string | null
  groupName: string | null
  entryText: string
  previousValue: string
  nextValue: string
  source: LexiconActionSource
}

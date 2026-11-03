import { useEffect, useRef, useState, type FormEvent, type PointerEvent as ReactPointerEvent } from 'react'
import clsx from 'clsx'

export type AppCommandDialogState = {
  kind: 'prompt' | 'confirm'
  title: string
  message?: string
  initialValue?: string
  placeholder?: string
  confirmLabel?: string
  cancelLabel?: string
  danger?: boolean
}

type AppCommandDialogProps = {
  state: AppCommandDialogState | null
  onConfirm: (value: string) => void
  onCancel: () => void
}

const defaultPosition = {
  left: Math.max(24, Math.round(window.innerWidth / 2 - 210)),
  top: Math.max(52, Math.round(window.innerHeight * 0.22)),
}

export function AppCommandDialog({ state, onConfirm, onCancel }: AppCommandDialogProps) {
  const [draft, setDraft] = useState('')
  const [position, setPosition] = useState(defaultPosition)
  const inputRef = useRef<HTMLInputElement | null>(null)
  const dragRef = useRef<{ pointerId: number; offsetX: number; offsetY: number } | null>(null)

  useEffect(() => {
    if (!state) {
      return
    }

    setDraft(state.initialValue ?? '')
    setPosition({
      left: Math.max(24, Math.round(window.innerWidth / 2 - 210)),
      top: Math.max(52, Math.round(window.innerHeight * 0.22)),
    })

    const focusTimer = window.setTimeout(() => {
      inputRef.current?.focus()
      inputRef.current?.select()
    }, 0)
    return () => window.clearTimeout(focusTimer)
  }, [state])

  useEffect(() => {
    if (!state) {
      return
    }

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        onCancel()
        return
      }

      if (event.key === 'Enter' && !event.isComposing) {
        event.preventDefault()
        onConfirm(state.kind === 'prompt' ? draft : '')
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [draft, onCancel, onConfirm, state])

  if (!state) {
    return null
  }

  const beginDrag = (event: ReactPointerEvent<HTMLElement>) => {
    if (event.button !== 0) {
      return
    }

    const target = event.target as HTMLElement
    if (target.closest('button, input, textarea, select')) {
      return
    }

    event.currentTarget.setPointerCapture(event.pointerId)
    dragRef.current = {
      pointerId: event.pointerId,
      offsetX: event.clientX - position.left,
      offsetY: event.clientY - position.top,
    }
  }

  const moveDialog = (event: ReactPointerEvent<HTMLElement>) => {
    const drag = dragRef.current
    if (!drag || drag.pointerId !== event.pointerId) {
      return
    }

    const maxLeft = Math.max(24, window.innerWidth - 444)
    const maxTop = Math.max(24, window.innerHeight - 220)
    setPosition({
      left: Math.min(Math.max(24, event.clientX - drag.offsetX), maxLeft),
      top: Math.min(Math.max(24, event.clientY - drag.offsetY), maxTop),
    })
  }

  const endDrag = (event: ReactPointerEvent<HTMLElement>) => {
    if (dragRef.current?.pointerId === event.pointerId) {
      dragRef.current = null
    }
  }

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    onConfirm(state.kind === 'prompt' ? draft : '')
  }

  return (
    <div className="app-command-dialog-layer" role="presentation">
      <form
        className={clsx('app-command-dialog', state.danger && 'danger')}
        role="dialog"
        aria-modal="true"
        aria-labelledby="app-command-dialog-title"
        onSubmit={submit}
        onPointerDown={beginDrag}
        onPointerMove={moveDialog}
        onPointerUp={endDrag}
        onPointerCancel={endDrag}
        style={{ left: position.left, top: position.top }}
      >
        <div className="app-command-dialog-titlebar">
          <div>
            <h2 id="app-command-dialog-title">{state.title}</h2>
            {state.message ? <p>{state.message}</p> : null}
          </div>
          <button className="inline-icon-button" type="button" onClick={onCancel} aria-label="关闭" title="关闭">
            ×
          </button>
        </div>

        {state.kind === 'prompt' ? (
          <input
            ref={inputRef}
            value={draft}
            placeholder={state.placeholder}
            onChange={(event) => setDraft(event.target.value)}
            aria-label={state.title}
          />
        ) : null}

        <div className="app-command-dialog-actions">
          <button className="ghost-button" type="button" onClick={onCancel}>
            {state.cancelLabel ?? '取消'}
          </button>
          <button className={state.danger ? 'danger-button' : 'action-button'} type="submit">
            {state.confirmLabel ?? '确认'}
          </button>
        </div>
      </form>
    </div>
  )
}

import { useCallback, useEffect, useId, useRef, useState } from 'react'

export function useAdminRowAction<Selection>() {
  const panelId = useId()
  const [selection, setSelection] = useState<Selection | null>(null)
  const [phase, setPhase] = useState<'ready' | 'pending' | 'failed'>('ready')
  const [success, setSuccess] = useState<string | null>(null)
  const heading = useRef<HTMLHeadingElement>(null)
  const openingButton = useRef<HTMLButtonElement | null>(null)
  const pending = useRef(false)
  const headingRef = useCallback((element: HTMLHeadingElement | null) => { heading.current = element }, [])

  useEffect(() => {
    if (selection !== null || !openingButton.current) return
    const button = openingButton.current
    openingButton.current = null
    if (button.isConnected && !button.disabled) button.focus()
    else heading.current?.focus()
  }, [selection])

  function open(next: Selection, button: HTMLButtonElement) {
    if (selection !== null || pending.current) return
    openingButton.current = button
    setSuccess(null)
    setPhase('ready')
    setSelection(next)
  }

  function cancel() {
    if (!pending.current) setSelection(null)
  }

  async function submit(save: () => Promise<void>, successKey: string) {
    if (selection === null || pending.current) return
    pending.current = true
    setPhase('pending')
    try {
      await save()
      setSuccess(successKey)
      setSelection(null)
      setPhase('ready')
    } catch {
      setPhase('failed')
    } finally {
      pending.current = false
    }
  }

  return { panelId, selection, phase, success, headingRef, open, cancel, submit }
}

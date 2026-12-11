import { useCallback, useEffect, useRef, useState } from 'react'
import { tenderFieldOrder, type TenderField, type TenderFieldErrors } from './tenderValidation'

export function useTenderFieldFeedback() {
  const [errors, setErrors] = useState<TenderFieldErrors>({})
  const form = useRef<HTMLFormElement>(null)
  const pendingFocus = useRef<TenderField | undefined>(undefined)

  const focusField = useCallback((field: TenderField) => {
    const control = form.current?.elements.namedItem(field)
    if (control instanceof HTMLElement) control.focus()
  }, [])

  useEffect(() => {
    if (pendingFocus.current) {
      focusField(pendingFocus.current)
      pendingFocus.current = undefined
    }
  }, [errors, focusField])

  function showErrors(nextErrors: TenderFieldErrors) {
    pendingFocus.current = tenderFieldOrder.find((field) => nextErrors[field])
    setErrors(nextErrors)
  }

  function clearError(field: TenderField) {
    setErrors((current) => current[field] ? { ...current, [field]: undefined } : current)
  }

  return { errors, form, focusField, showErrors, clearError }
}

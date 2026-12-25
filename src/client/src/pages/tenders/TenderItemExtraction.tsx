import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { maxEnvelopeBytes } from '../../api/bidApi'
import { ApiError } from '../../api/httpClient'
import { downloadRequirements, extractTenderItems, type ItemExtraction } from '../../api/tenderApi'
import { TenderItemFields } from './TenderRequirements'
import { invalidTenderItemField, tenderItemFields, type DraftItem } from './tenderPricing'

type ReviewRow = {
  key: number; selected: boolean; item: DraftItem; page: number; quote: string; reason: string
}

export function TenderItemExtraction({ entityId, tenderId, file, capacity, onAdd, disabled }: {
  entityId: string; tenderId?: string; file?: File; capacity: number
  onAdd: (items: DraftItem[]) => void; disabled: boolean
}) {
  const { t, i18n } = useTranslation()
  const number = new Intl.NumberFormat(i18n.language)
  const panel = useRef<HTMLFieldSetElement>(null)
  const pending = useRef<AbortController | undefined>(undefined)
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<ItemExtraction>()
  const [rows, setRows] = useState<ReviewRow[]>([])
  const [error, setError] = useState<'noText' | 'extractFailed' | 'capacity' | 'complete'>()
  const [added, setAdded] = useState(0)
  const [validate, setValidate] = useState(false)
  const selected = rows.filter(row => row.selected)

  useEffect(() => () => pending.current?.abort(), [])

  async function extract() {
    if (pending.current || (!file && !tenderId)) return
    const controller = new AbortController()
    pending.current = controller
    setBusy(true)
    setResult(undefined)
    setError(undefined)
    setAdded(0)
    try {
      const pdf = file ?? await downloadRequirements('entity', entityId, tenderId ?? '', controller.signal)
      const extraction = await extractTenderItems(entityId, pdf, controller.signal)
      if (controller.signal.aborted) return
      setResult(extraction)
      setRows(extraction.suggestions.map((suggestion, key) => ({
        key, selected: false, page: suggestion.page, quote: suggestion.quote, reason: suggestion.reason,
        item: {
          nameEn: suggestion.nameEn ?? '', nameAr: suggestion.nameAr ?? '',
          quantity: suggestion.quantity ?? '', unitEn: suggestion.unitEn ?? '', unitAr: suggestion.unitAr ?? '',
          descriptionEn: suggestion.descriptionEn ?? '', descriptionAr: suggestion.descriptionAr ?? '',
        },
      })))
    } catch (failure) {
      if (!controller.signal.aborted)
        setError(failure instanceof ApiError && failure.status === 422 ? 'noText' : 'extractFailed')
    } finally {
      pending.current = undefined
      if (!controller.signal.aborted) setBusy(false)
    }
  }

  function update(key: number, patch: Partial<Pick<ReviewRow, 'selected' | 'item'>>) {
    setRows(previous => previous.map(row => row.key === key ? { ...row, ...patch } : row))
    setAdded(0)
    setError(undefined)
  }

  function addSelected() {
    if (selected.length === 0) return
    if (selected.length > capacity) {
      setError('capacity')
      return
    }
    for (const row of selected) {
      const field = tenderItemFields.find(name => invalidTenderItemField(row.item, name))
      if (field) {
        setValidate(true)
        setError('complete')
        panel.current?.querySelector<HTMLInputElement>(`[data-item-row="${row.key}"] [data-tender-item-field="${field}"]`)?.focus()
        return
      }
    }
    onAdd(selected.map(row => row.item))
    setRows(previous => previous.filter(row => !row.selected))
    setValidate(false)
    setError(undefined)
    setAdded(selected.length)
    panel.current?.focus()
  }

  return <fieldset ref={panel} className="tender-fieldset" disabled={disabled} tabIndex={-1}>
    <legend>{t('itemExtraction.title')}</legend>
    <p>{t('itemExtraction.hint')}</p>
    <div className="tender-actions">
      <button type="button" className="btn btn--secondary"
        disabled={busy || capacity === 0 || rows.length > 0 || Boolean(file && file.size > maxEnvelopeBytes)}
        onClick={() => void extract()}>{t('itemExtraction.extract')}</button>
      {rows.length > 0 && <button type="button" className="btn btn--secondary" onClick={() => {
        setRows([])
        setResult(undefined)
        setError(undefined)
        setValidate(false)
      }}>{t('itemExtraction.discard')}</button>}
    </div>
    {busy && <p role="status">{t('itemExtraction.extracting')}</p>}
    {error && <p role="alert" className="form-card__error">{t(`itemExtraction.${error}`)}</p>}
    {result && <div role="status">
      <p>{t('technicalChecklist.coverage', { read: result.pagesRead, count: result.pageCount })}</p>
      {result.partial && <p>{t('itemExtraction.partial')}</p>}
      {!result.suggestions.length && <p>{t(result.model === 'stub' ? 'itemExtraction.demo' : 'itemExtraction.none')}</p>}
    </div>}
    {rows.map(row => <fieldset key={row.key} data-item-row={row.key} className="tender-fieldset">
      <legend>{t('itemExtraction.suggestion', { number: number.format(row.key + 1) })}</legend>
      <label className="role-picker__option">
        <input type="checkbox" checked={row.selected} onChange={event => update(row.key, { selected: event.currentTarget.checked })} />
        {t('itemExtraction.select')}
      </label>
      <TenderItemFields item={row.item} validate={validate && row.selected} onChange={item => update(row.key, { item })} />
      <p className="tender-description"><strong>{t('itemExtraction.reason')}</strong> <bdi>{row.reason}</bdi></p>
      <p className="tender-description"><strong>{t('technicalChecklist.page', { page: number.format(row.page) })}</strong> <q dir="auto">{row.quote}</q></p>
    </fieldset>)}
    {rows.length > 0 && <button type="button" className="btn btn--primary" disabled={selected.length === 0 || capacity === 0}
      onClick={addSelected}>{t('itemExtraction.add')}</button>}
    {added > 0 && <p role="status">{t('itemExtraction.added', { count: added })}</p>}
    {capacity === 0 && <p>{t('itemExtraction.capacity')}</p>}
  </fieldset>
}

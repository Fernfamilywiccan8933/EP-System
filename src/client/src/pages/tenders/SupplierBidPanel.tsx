import { useCallback, useEffect, useId, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import {
  bidEnvelopes, downloadBidDocument, envelopeOf, getBidWorkspace, maxEnvelopeBytes, submitFinalBid,
  uploadBidDocument, type BidEnvelope,
} from '../../api/bidApi'
import { ApiError } from '../../api/httpClient'
import { useApiRequest } from '../../api/useApiRequest'
import { useActiveOrganization } from '../../auth/organizations'
import { LoadingPanel } from '../../components/LoadingPanel'
import { RecordDetails } from '../../components/RecordDetails'
import { shortReference } from '../../components/shortReference'
import type { TenderRequirements } from '../../api/tenderApi'
import { QuoteSummary } from './TenderRequirements'
import { normalizeDecimalInput, previewQuote } from './tenderPricing'
import { languageFor } from './tenderPresentation'
import { TenderDate } from './TenderElements'

type EnvelopeFiles = Partial<Record<BidEnvelope, File>>
type Feedback = { key: string; envelope?: BidEnvelope }
type Operation = { kind: 'upload' | 'download' | 'submit'; envelope?: BidEnvelope }

function fileError(file?: File) {
  if (!file) return
  if (file.size > maxEnvelopeBytes) return 'tooLarge'
  if (!file.size || (!file.name.toLowerCase().endsWith('.pdf') && file.type !== 'application/pdf')) return 'invalidPdf'
}

export function SupplierBidPanel({ supplierId, tenderId, deadline, now, canSubmit, requirements }: {
  supplierId: string; tenderId: string; deadline: string; now: number; canSubmit: boolean; requirements?: TenderRequirements | null
}) {
  const { t, i18n } = useTranslation()
  const activeOrganization = useActiveOrganization(i18n.language)
  const organization = activeOrganization?.name ?? t('common.supplierOrganization')
  const id = useId()
  const confirmation = useRef<HTMLDialogElement>(null)
  const fileInputs = useRef<Partial<Record<BidEnvelope, HTMLInputElement | null>>>({})
  const receiptHeading = useRef<HTMLHeadingElement>(null)
  const focusReceipt = useRef(false)
  const activeRequest = useRef<AbortController | null>(null)
  const [operation, setOperation] = useState<Operation>()
  const [unitPrices, setUnitPrices] = useState<string[]>([])
  const quote = requirements ? previewQuote(requirements, unitPrices) : undefined
  const arabic = languageFor(i18n.language) === 'ar'
  const [files, setFiles] = useState<EnvelopeFiles>({})
  const [error, setError] = useState<Feedback>()
  const [notice, setNotice] = useState<Feedback>()
  const load = useCallback((signal: AbortSignal) => getBidWorkspace(supplierId, tenderId, signal), [supplierId, tenderId])
  const { state, retry, updateData } = useApiRequest(load)
  const workspace = state.status === 'loaded' ? state.data : undefined
  const receipt = workspace?.receipt
  const open = Date.parse(deadline) > now
  const editable = canSubmit && open && !receipt
  const ready = editable && (!requirements || Boolean(quote)) && bidEnvelopes.every(envelope =>
    workspace?.documents.some(document => envelopeOf(document) === envelope) && !files[envelope])

  useEffect(() => () => activeRequest.current?.abort(), [])
  useEffect(() => {
    if (receipt && focusReceipt.current) {
      focusReceipt.current = false
      receiptHeading.current?.focus()
    }
  }, [receipt])

  async function run(next: Operation, action: (signal: AbortSignal) => Promise<void>) {
    if (activeRequest.current) return
    const controller = new AbortController()
    activeRequest.current = controller
    setOperation(next)
    setError(undefined)
    setNotice(undefined)
    try {
      await action(controller.signal)
    } catch (failure) {
      if (!controller.signal.aborted) {
        const problem = failure instanceof ApiError ? failure : undefined
        const key = problem?.status === 403 ? 'forbidden'
          : problem?.status === 503 ? 'storageUnavailable'
          : problem?.status === 413 ? 'tooLarge'
          : next.kind === 'upload' && (problem?.status === 400 || problem?.status === 415) ? 'invalidPdf'
          : `${next.kind}Failed`
        setError({ key, envelope: next.envelope })
        if (next.kind === 'submit') retry()
      }
    } finally {
      if (activeRequest.current === controller) activeRequest.current = null
      if (!controller.signal.aborted) setOperation(undefined)
    }
  }

  function selectFile(envelope: BidEnvelope, file?: File) {
    setNotice(undefined)
    setError(undefined)
    setFiles(previous => ({ ...previous, [envelope]: file }))
  }

  function clearSelection(envelope: BidEnvelope) {
    const input = fileInputs.current[envelope]
    if (input) input.value = ''
    selectFile(envelope)
  }

  function upload(envelope: BidEnvelope) {
    const file = files[envelope]
    if (!file || fileError(file) || !editable) return
    void run({ kind: 'upload', envelope }, async (signal) => {
      const document = await uploadBidDocument(supplierId, tenderId, envelope, file, signal)
      if (signal.aborted) return
      updateData(previous => ({
        ...previous,
        documents: [...previous.documents.filter(item => envelopeOf(item) !== envelope), document],
      }))
      const input = fileInputs.current[envelope]
      if (input) input.value = ''
      setFiles(previous => ({ ...previous, [envelope]: undefined }))
      setNotice({ key: 'uploaded', envelope })
    })
  }

  function submit() {
    confirmation.current?.close()
    if (!ready) return
    void run({ kind: 'submit' }, async (signal) => {
      const result = await submitFinalBid(supplierId, tenderId, signal, quote?.lines.map(line => line.unitPrice))
      if (signal.aborted) return
      focusReceipt.current = true
      updateData(previous => ({ ...previous, receipt: result }))
      setNotice({ key: 'submitted' })
    })
  }

  function download(envelope: BidEnvelope) {
    void run({ kind: 'download', envelope }, async (signal) => {
      const content = await downloadBidDocument(supplierId, tenderId, envelope, signal)
      if (signal.aborted) return
      const url = URL.createObjectURL(content)
      const link = document.createElement('a')
      link.href = url
      link.download = `${envelope}.pdf`
      link.click()
      window.setTimeout(() => URL.revokeObjectURL(url), 1000)
    })
  }

  const feedback = (message: Feedback) => t(`bids.${message.key}`, {
    envelope: message.envelope && t(`bids.${message.envelope}`),
  })

  return <section className="tender-panel bid-panel" aria-labelledby={`${id}-title`}>
    <h2 id={`${id}-title`}>{t('bids.heading')}</h2>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <div className="bid-panel__actions">
      <p className="form-card__error" role="alert">{t('bids.loadFailed')}</p>
      <button className="btn btn--secondary" type="button" onClick={retry}>{t('common.retry')}</button>
    </div>}
    {workspace && <>
      {receipt ? <section className="bid-receipt" aria-labelledby={`${id}-receipt`}>
        <h3 id={`${id}-receipt`} ref={receiptHeading} tabIndex={-1}>{t('bids.receipt')}</h3>
        <dl className="tender-review">
          <div><dt>{t('bids.reference')}</dt><dd><bdi className="reference" dir="ltr">{shortReference(receipt.id)}</bdi></dd></div>
          <div><dt>{t('bids.organization')}</dt><dd><bdi>{organization}</bdi></dd></div>
          <div><dt>{t('bids.submittedAt')}</dt><dd><TenderDate value={receipt.submittedAtUtc} exact /></dd></div>
        </dl>
        <RecordDetails recordId={receipt.id} />
        {receipt.quote && <QuoteSummary quote={receipt.quote} requirements={requirements} />}
        <p>{t('bids.locked')}</p>
      </section> : <p>{t(!open ? 'bids.closed' : canSubmit ? 'bids.instructions' : 'bids.readOnly')}</p>}

      <div className="tender-translations">
        {bidEnvelopes.map(envelope => {
          const saved = workspace.documents.find(document => envelopeOf(document) === envelope)
          const inputId = `${id}-${envelope}`
          const invalidFile = fileError(files[envelope])
          return <fieldset className="tender-fieldset bid-envelope" key={envelope}>
            <legend>{t(`bids.${envelope}`)}</legend>
            <p>{saved ? <>{t('bids.uploadedAt')} <TenderDate value={saved.uploadedAtUtc} exact /></> : t('bids.noFile')}</p>
            {editable && <div className="form-field">
              <label htmlFor={inputId} className="form-field__label">{t(`bids.choose.${envelope}`)}</label>
              <input ref={input => { fileInputs.current[envelope] = input }} id={inputId} type="file"
                accept=".pdf,application/pdf" className="form-field__input"
                disabled={Boolean(operation)} onChange={event => selectFile(envelope, event.currentTarget.files?.[0])}
                aria-invalid={Boolean(invalidFile) || undefined}
                aria-describedby={invalidFile ? `${inputId}-error` : error?.envelope === envelope ? `${id}-error` : undefined} />
              {invalidFile && <p id={`${inputId}-error`} role="alert" className="form-card__error">
                {t(`bids.${invalidFile}`)}
              </p>}
            </div>}
            <div className="bid-panel__actions">
              {editable && <button type="button" className="btn btn--primary"
                disabled={!files[envelope] || Boolean(invalidFile) || Boolean(operation)}
                onClick={() => upload(envelope)}>{t(`bids.upload.${envelope}`)}</button>}
              {editable && files[envelope] && <button type="button" className="btn btn--secondary"
                disabled={Boolean(operation)} onClick={() => clearSelection(envelope)}>{t(`bids.clear.${envelope}`)}</button>}
              {saved && <button type="button" className="btn btn--secondary"
                disabled={Boolean(operation)} onClick={() => download(envelope)}>{t(`bids.download.${envelope}`)}</button>}
            </div>
          </fieldset>
        })}
      </div>
      {editable && requirements && <fieldset className="tender-fieldset" disabled={Boolean(operation)}>
        <legend>{t('pricing.quote')}</legend>
        <p>{t('pricing.quoteHint', { currency: requirements.currency })}</p>
        <div className="form-grid">
          {requirements.items.map((item, index) => <label key={index} className="form-field">
            <span>{t('pricing.unitPrice')} · <bdi>{arabic ? item.nameAr : item.nameEn}</bdi></span>
            <input className="form-field__input" inputMode="decimal" dir="ltr" value={unitPrices[index] ?? ''}
              onChange={event => {
                const value = normalizeDecimalInput(event.currentTarget.value)
                setUnitPrices(previous => requirements.items.map((_, position) =>
                  position === index ? value : previous[position] ?? ''))
              }} />
          </label>)}
        </div>
        {quote && <QuoteSummary quote={quote} requirements={requirements} />}
        {!quote && unitPrices.every(value => value.trim()) && unitPrices.length === requirements.items.length
          && <p className="form-card__error">{t('pricing.invalidQuote')}</p>}
      </fieldset>}
      {editable && <div className="bid-panel__actions">
        <button type="button" className="btn btn--primary" disabled={!ready || Boolean(operation)}
          onClick={() => confirmation.current?.showModal()}>{t('bids.submit')}</button>
      </div>}
    </>}
    {operation && <p role="status">{t(`bids.${operation.kind}Pending`)}</p>}
    {notice && <p role="status" className="tender-success">{feedback(notice)}</p>}
    {error && <p id={`${id}-error`} role="alert" className="form-card__error">{feedback(error)}</p>}
    <dialog ref={confirmation} className="draft-leave-dialog" aria-labelledby={`${id}-confirmation`}
      aria-describedby={`${id}-confirmation-description`}>
      <h3 id={`${id}-confirmation`}>{t('bids.confirmTitle')}</h3>
      <p id={`${id}-confirmation-description`}>{t('bids.confirmText', { organization })}</p>
      {quote && <QuoteSummary quote={quote} requirements={requirements} />}
      <div className="bid-panel__actions">
        <button autoFocus type="button" className="btn btn--secondary"
          onClick={() => confirmation.current?.close()}>{t('tenders.cancel')}</button>
        <button type="button" className="btn btn--primary" disabled={!ready || Boolean(operation)}
          onClick={submit}>{t('bids.confirm')}</button>
      </div>
    </dialog>
  </section>
}

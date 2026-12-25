import { useCallback, useId, useMemo, useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { evaluationApi, type AdvisoryResult, type EvaluationApi, type FinancialBid, type TechnicalBid, type TechnicalComparison } from '../../api/evaluationApi'
import { ApiError } from '../../api/httpClient'
import { useApiRequest } from '../../api/useApiRequest'
import { LoadingPanel } from '../../components/LoadingPanel'
import { Pagination } from '../../components/Pagination'
import { RecordDetails } from '../../components/RecordDetails'
import { shortReference } from '../../components/shortReference'
import type { TenderRequirements } from '../../api/tenderApi'
import { QuoteSummary } from './TenderRequirements'
import { TenderDate } from './TenderElements'
import { normalizeDecimalInput } from './tenderPricing'

export function TenderEvaluationPanel({ entityId, tenderId, deadline, now, requirements }: {
  entityId: string; tenderId: string; deadline: string; now: number; requirements?: TenderRequirements | null
}) {
  const { t } = useTranslation()
  const api = useMemo(() => evaluationApi(entityId, tenderId), [entityId, tenderId])
  const { state, retry } = useApiRequest(api.get)
  const action = useEvaluationAction()
  const id = useId()
  const [currency, setCurrency] = useState('')
  const confirmRelease = useRef<HTMLDialogElement>(null)
  const [release, setRelease] = useState<'technical' | 'financial'>('technical')

  function askToOpen(envelope: 'technical' | 'financial') {
    setRelease(envelope)
    confirmRelease.current?.showModal()
  }

  if (state.status === 'failed' && state.error instanceof ApiError && state.error.status === 403) return null
  if (state.status === 'loading') return <LoadingPanel />
  if (state.status === 'failed') return <RequestError retry={retry} />
  const opening = state.data
  const openingCurrency = opening.tenderCurrency ?? currency

  return <section className="tender-panel bid-panel" aria-labelledby={id}>
    <h2 id={id}>{t('evaluation.heading')}</h2>
    {opening.canManageCommittee && <CommitteePanel api={api} />}
    <div className="tender-translations">
      <div className="panel bid-panel">
        <h3>{t('evaluation.technical')}</h3>
        <p>{opening.technicalOpenedAtUtc
          ? <>{t('evaluation.released')} <TenderDate value={opening.technicalOpenedAtUtc} exact /></>
          : t('evaluation.sealed')}</p>
        {opening.canOpen && !opening.technicalOpenedAtUtc && (
          Date.parse(deadline) <= now
            ? <button type="button" className="btn btn--primary" disabled={action.busy}
                onClick={() => askToOpen('technical')}>{t('evaluation.openTechnical')}</button>
            : <p>{t('evaluation.waitDeadline')}</p>
        )}
      </div>
      <div className="panel bid-panel">
        <h3>{t('evaluation.financial')}</h3>
        <p>{opening.financialOpenedAtUtc
          ? <>{t('evaluation.released')} <TenderDate value={opening.financialOpenedAtUtc} exact /> · <bdi>{opening.currency}</bdi></>
          : t('evaluation.sealed')}</p>
        {opening.canOpen && opening.technicalOpenedAtUtc && !opening.financialOpenedAtUtc && (
          <form className="bid-panel" onSubmit={event => { event.preventDefault(); askToOpen('financial') }}>
            <p>{t('evaluation.financialHint')}</p>
            {opening.tenderCurrency ? <p>{t('evaluation.currency')} <bdi>{openingCurrency}</bdi></p> : <div className="form-field">
              <label htmlFor={`${id}-currency`}>{t('evaluation.currency')}</label>
              <input id={`${id}-currency`} className="form-field__input" type="text" dir="ltr" placeholder="USD"
                required pattern="[A-Za-z]{3}" maxLength={3} value={currency} onChange={event => setCurrency(event.target.value.toUpperCase())} />
            </div>}
            <button className="btn btn--primary" disabled={action.busy}>{t('evaluation.openFinancial')}</button>
          </form>
        )}
      </div>
    </div>
    <dialog ref={confirmRelease} className="draft-leave-dialog" aria-labelledby={`${id}-confirm`}>
      <h3 id={`${id}-confirm`}>{t(release === 'technical' ? 'evaluation.openTechnical' : 'evaluation.openFinancial')}</h3>
      <p>{t(release === 'technical' ? 'evaluation.confirmTechnical' : 'evaluation.confirmFinancial', { currency: openingCurrency })}</p>
      <div className="bid-panel__actions">
        <button autoFocus type="button" className="btn btn--secondary" onClick={() => confirmRelease.current?.close()}>{t('tenders.cancel')}</button>
        <button type="button" className="btn btn--primary" disabled={action.busy} onClick={() => {
          confirmRelease.current?.close()
          void action.run(async () => {
            if (release === 'technical') await api.openTechnical()
            else await api.openFinancial(openingCurrency)
            retry()
          })
        }}>{t('evaluation.confirmRelease')}</button>
      </div>
    </dialog>
    <Feedback {...action} />
    {opening.canReviewTechnical && opening.technicalOpenedAtUtc && <TechnicalPanel api={api}
      passingScore={opening.technicalPassingScore} locked={Boolean(opening.financialOpenedAtUtc)} />}
    {opening.canReviewFinancial && opening.financialOpenedAtUtc && opening.currency && <FinancialPanel api={api} currency={opening.currency} requirements={requirements} locked={Boolean(opening.financialReviewsLocked)} />}
  </section>
}

function CommitteePanel({ api }: { api: EvaluationApi }) {
  const { t } = useTranslation()
  const id = useId()
  const [email, setEmail] = useState('')
  const [technical, setTechnical] = useState(false)
  const [financial, setFinancial] = useState(false)
  const { state, retry, updateData } = useApiRequest(api.committee)
  const action = useEvaluationAction()
  return <section className="panel bid-panel" aria-labelledby={id}>
    <h3 id={id}>{t('evaluation.committee')}</h3>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <RequestError retry={retry} />}
    {state.status === 'loaded' && <>
      <form className="bid-panel" onSubmit={event => {
        event.preventDefault()
        void action.run(async () => {
          const member = await api.assign(email.trim(), technical, financial)
          updateData(list => [...list.filter(item => item.membershipId !== member.membershipId), member])
          setEmail('')
          setTechnical(false)
          setFinancial(false)
        })
      }}>
        <div className="form-field">
          <label htmlFor={`${id}-email`}>{t('evaluation.memberEmail')}</label>
          <input className="form-field__input" id={`${id}-email`} dir="ltr" type="email" value={email}
            onChange={event => setEmail(event.target.value)} required />
        </div>
        <fieldset className="role-picker">
          <legend>{t('evaluation.reviewerRoles')}</legend>
          <label className="role-picker__option">
            <input type="checkbox" checked={technical} onChange={event => setTechnical(event.currentTarget.checked)} />
            {t('roles.TechnicalReviewer')}
          </label>
          <label className="role-picker__option">
            <input type="checkbox" checked={financial} onChange={event => setFinancial(event.currentTarget.checked)} />
            {t('roles.FinancialReviewer')}
          </label>
        </fieldset>
        <button className="btn btn--secondary" disabled={action.busy || (!technical && !financial)}>{t('evaluation.assign')}</button>
      </form>
      {state.data.length ? <ul className="bid-panel">
        {state.data.map(member => <li className="bid-panel__actions" key={member.membershipId}>
          <bdi>{member.email}</bdi>
          {member.canReviewTechnical && <span>{t('roles.TechnicalReviewer')}</span>}
          {member.canReviewFinancial && <span>{t('roles.FinancialReviewer')}</span>}
          <button type="button" className="btn btn--secondary" disabled={action.busy} onClick={() => {
            setEmail(member.email)
            setTechnical(member.canReviewTechnical)
            setFinancial(member.canReviewFinancial)
            document.getElementById(`${id}-email`)?.focus()
          }}>{t('evaluation.editReviewer')}</button>
          <button type="button" className="btn btn--secondary" disabled={action.busy} onClick={() => {
            if (window.confirm(t('evaluation.confirmRemove', { email: member.email }))) {
              void action.run(async () => {
                await api.remove(member.membershipId)
                updateData(list => list.filter(item => item.membershipId !== member.membershipId))
              })
            }
          }}>{t('evaluation.remove')}</button>
        </li>)}
      </ul> : <p>{t('evaluation.noMembers')}</p>}
    </>}
    <Feedback {...action} />
  </section>
}

function TechnicalPanel({ api, locked, passingScore }: { api: EvaluationApi; locked: boolean; passingScore: number }) {
  const { t, i18n } = useTranslation()
  const [page, setPage] = useState(1)
  const load = useCallback((signal: AbortSignal) => api.technicalBids(page, signal), [api, page])
  const { state, retry, updateData } = useApiRequest(load)
  const label = t('evaluation.technicalReviews')
  return <section className="panel bid-panel">
    <h3>{label}</h3>
    <p>{locked ? t('evaluation.technicalLocked') : t('evaluation.technicalHint', {
      score: new Intl.NumberFormat(i18n.language).format(passingScore),
    })}</p>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <RequestError retry={retry} />}
    {state.status === 'loaded' && <>
      {state.data.items.length === 0 && <p>{t('evaluation.noBids')}</p>}
      {state.data.items.map(bid => <TechnicalRow key={bid.id} api={api} bid={bid} locked={locked} passingScore={passingScore} save={async evaluation => {
        const result = await api.saveTechnical(bid.id, evaluation)
        updateData(data => ({ ...data, items: data.items.map(row => row.id === bid.id ? { ...row, evaluation: result } : row) }))
      }} />)}
    </>}
    <Pagination label={label} page={page} hasNext={state.status === 'loaded' && state.data.hasNextPage}
      pending={state.status === 'loading'} onPageChange={setPage} />
  </section>
}

function FinancialPanel({ api, currency, requirements, locked }: {
  api: EvaluationApi; currency: string; requirements?: TenderRequirements | null; locked: boolean
}) {
  const { t } = useTranslation()
  const [page, setPage] = useState(1)
  const load = useCallback((signal: AbortSignal) => api.financialBids(page, signal), [api, page])
  const { state, retry, updateData } = useApiRequest(load)
  const label = t('evaluation.financialReviews')
  return <section className="panel bid-panel">
    <h3>{label}</h3>
    <p>{t(locked ? 'pricing.financialLocked' : requirements ? 'pricing.reviewQuote' : 'evaluation.financialReviewHint', { currency })}</p>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <RequestError retry={retry} />}
    {state.status === 'loaded' && <>
      {state.data.items.length === 0 && <p>{t('evaluation.noBids')}</p>}
      {state.data.items.map(bid => <FinancialRow key={bid.id} api={api} bid={bid} requirements={requirements} locked={locked} save={async evaluation => {
        const result = await api.saveFinancial(bid.id, evaluation)
        updateData(data => ({ ...data, items: data.items.map(row => row.id === bid.id ? { ...row, evaluation: result } : row) }))
      }} />)}
    </>}
    <Pagination label={label} page={page} hasNext={state.status === 'loaded' && state.data.hasNextPage}
      pending={state.status === 'loading'} onPageChange={setPage} />
  </section>
}

function TechnicalRow({ api, bid, locked, passingScore, save }: {
  api: EvaluationApi; bid: TechnicalBid; locked: boolean; passingScore: number
  save: (value: { qualityScore: number; notes: string }) => Promise<void>
}) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const formatter = new Intl.NumberFormat(i18n.language, { maximumFractionDigits: 2 })
  const [scoreInput, setScoreInput] = useState(bid.evaluation?.qualityScore?.toString() ?? '')
  const [scoreError, setScoreError] = useState(false)
  const normalized = normalizeDecimalInput(scoreInput.trim())
  const score = /^\d{1,3}(\.\d{1,2})?$/.test(normalized) && Number(normalized) <= 100 ? Number(normalized) : undefined
  const action = useEvaluationAction()
  const evaluation = bid.evaluation
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (score === undefined) {
      setScoreError(true)
      event.currentTarget.querySelector<HTMLInputElement>('input[name="score"]')?.focus()
      return
    }
    const fields = new FormData(event.currentTarget)
    void action.run(() => save({ qualityScore: score, notes: String(fields.get('notes')) }))
  }
  return <article className="panel bid-panel">
    <BidSummary api={api} bid={bid} envelope="technical" available={bid.hasTechnicalDocument} />
    {locked ? evaluation && <p>
      {t(evaluation.passed ? 'evaluation.pass' : 'evaluation.fail')}
      {evaluation.qualityScore !== null && <> · {formatter.format(evaluation.qualityScore)} / {formatter.format(100)}</>}
    </p> : (
      <form className="bid-panel" onSubmit={submit}>
        <div className="form-field">
          <label htmlFor={`${id}-score`}>{t('evaluation.quality')}</label>
          <input id={`${id}-score`} name="score" inputMode="decimal" dir="ltr" className="form-field__input" value={scoreInput}
            aria-invalid={scoreError || undefined}
            aria-describedby={scoreError ? `${id}-score-error` : undefined}
            onChange={event => { setScoreInput(event.currentTarget.value); setScoreError(false) }} />
          {scoreError && <p role="alert" className="form-card__error" id={`${id}-score-error`}>{t('evaluation.scoreInvalid')}</p>}
          {score !== undefined && <p role="status">{t(score >= passingScore ? 'evaluation.scorePass' : 'evaluation.scoreFail')}</p>}
        </div>
        <Notes id={`${id}-notes`} value={bid.evaluation?.notes} />
        <button className="btn btn--primary" disabled={action.busy}>{t('evaluation.save')}</button>
      </form>
    )}
    {locked && bid.evaluation?.notes && <p>{bid.evaluation.notes}</p>}
    <Feedback {...action} />
  </article>
}

function FinancialRow({ api, bid, save, locked, requirements }: {
  api: EvaluationApi; bid: FinancialBid; locked: boolean; requirements?: TenderRequirements | null
  save: (value: { price?: number; notes: string }) => Promise<void>
}) {
  const { t } = useTranslation()
  const id = useId()
  const action = useEvaluationAction()
  return <article className="panel bid-panel">
    <BidSummary api={api} bid={bid} envelope="financial" available={bid.hasFinancialDocument} />
    {bid.quote && <QuoteSummary quote={bid.quote} requirements={requirements} />}
    {locked && bid.evaluation?.notes && <p>{bid.evaluation.notes}</p>}
    {bid.hasFinancialDocument && !locked && <form className="bid-panel" onSubmit={event => {
      event.preventDefault()
      const fields = new FormData(event.currentTarget)
      void action.run(() => save({ price: bid.quote ? undefined : Number(fields.get('price')), notes: String(fields.get('notes')) }))
    }}>
      {!bid.quote && <div className="form-field">
        <label htmlFor={`${id}-price`}>{t('evaluation.price')}</label>
        <input id={`${id}-price`} name="price" type="number" min="0.01" step="0.01" required
          className="form-field__input" defaultValue={bid.evaluation?.price ?? ''} />
      </div>}
      <Notes id={`${id}-notes`} value={bid.evaluation?.notes} />
      <button className="btn btn--primary" disabled={action.busy}>{t(bid.quote ? 'pricing.confirmQuote' : 'evaluation.save')}</button>
    </form>}
    <Feedback {...action} />
  </article>
}

function BidSummary({ bid, api, envelope, available }: {
  bid: TechnicalBid | FinancialBid; api: EvaluationApi; envelope: 'technical' | 'financial'; available: boolean
}) {
  const { t } = useTranslation()
  const action = useEvaluationAction()
  return <>
    <h4>{t('bids.reference')} <bdi className="reference" dir="ltr">{shortReference(bid.id)}</bdi></h4>
    <RecordDetails recordId={bid.id} />
    <p><TenderDate value={bid.submittedAtUtc} exact /></p>
    {available ? <button className="btn btn--secondary" type="button" disabled={action.busy} onClick={() => {
      void action.run(async () => {
        const content = await api.download(envelope, bid.id)
        const url = URL.createObjectURL(content)
        const link = document.createElement('a')
        link.href = url
        link.download = `${envelope}.pdf`
        link.click()
        window.setTimeout(() => URL.revokeObjectURL(url), 1000)
      }, false)
    }}>{t(`bids.download.${envelope}`)}</button> : <p>{t('evaluation.noFile')}</p>}
    <Feedback {...action} />
    {available && <EnvelopeAdvisory api={api} envelope={envelope} bidId={bid.id} />}
  </>
}

function EnvelopeAdvisory({ api, envelope, bidId }: {
  api: EvaluationApi; envelope: 'technical' | 'financial'; bidId: string
}) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const action = useEvaluationAction()
  const [notes, setNotes] = useState<{ result: AdvisoryResult; language: string }>()
  return <section className="panel bid-panel" aria-labelledby={id}>
    <h5 id={id}>{t('advisory.heading')}</h5>
    <p id={`${id}-help`}>{t('advisory.disclaimer')}</p>
    <button type="button" className="btn btn--secondary" aria-describedby={`${id}-help`} disabled={action.busy}
      onClick={() => {
        const language = i18n.resolvedLanguage ?? 'en'
        void action.run(async () => {
          setNotes(undefined)
          setNotes({ result: await api.analyze(envelope, bidId), language })
        }, false)
      }}>{t('advisory.generate')}</button>
    <Feedback {...action} />
    {notes && <>
        <p>{t(notes.result.model === 'stub' ? 'advisory.demo' : 'advisory.local')}</p>
        {notes.result.comparison ? <ChecklistFindings result={notes.result.comparison} language={notes.language} />
          : <div role="status" lang={notes.language} dir="auto">
            <p>{notes.result.summary}</p>
            <ul>
              {notes.result.reviewPoints.map((point, index) => <li key={index}>{point}</li>)}
            </ul>
          </div>}
    </>}
  </section>
}

function ChecklistFindings({ result, language }: { result: TechnicalComparison; language: string }) {
  const { t, i18n } = useTranslation()
  const heading = useId()
  const number = new Intl.NumberFormat(i18n.language)
  return <section aria-labelledby={heading}>
    <h6 id={heading}>{t('advisory.comparison.title')}</h6>
    <p role="status">{result.pageCount === null ? t('advisory.comparison.unreadable')
      : t('advisory.comparison.coverage', { pages: number.format(result.pagesRead), total: number.format(result.pageCount) })}</p>
    {result.partial && <p>{t('advisory.comparison.partial')}</p>}
    <ol className="pricing-lines">
      {result.findings.map(({ requirement, finding }) => <li key={finding.number} className="panel bid-panel tender-description">
        <strong dir="auto">{requirement.requirement}</strong>
        <p>{t(`advisory.comparison.status.${finding.status}`)}</p>
        <p><strong>{t('advisory.comparison.reason')}</strong> <bdi lang={language}>{finding.reason}</bdi></p>
        {requirement.page !== null && requirement.page !== undefined && requirement.quote && <p>
          <strong>{t('advisory.comparison.tenderPage', { page: number.format(requirement.page) })}</strong>{' '}
          <q dir="auto">{requirement.quote}</q>
        </p>}
        {finding.page !== null && finding.quote && <p>
          <strong>{t('advisory.comparison.bidPage', { page: number.format(finding.page) })}</strong>{' '}
          <q dir="auto">{finding.quote}</q>
        </p>}
      </li>)}
    </ol>
  </section>
}

function Notes({ id, value }: { id: string; value?: string }) {
  const { t } = useTranslation()
  return <div className="form-field">
    <label htmlFor={id}>{t('evaluation.notes')}</label>
    <textarea id={id} name="notes" className="form-field__input" maxLength={2000} rows={2} defaultValue={value} />
  </div>
}

function RequestError({ retry }: { retry: () => void }) {
  const { t } = useTranslation()
  return <div className="bid-panel__actions">
    <p role="alert" className="form-card__error">{t('evaluation.failed')}</p>
    <button className="btn btn--secondary" type="button" onClick={retry}>{t('common.retry')}</button>
  </div>
}

function Feedback({ busy, error, saved }: { busy: boolean; error?: string; saved: boolean }) {
  const { t } = useTranslation()
  if (error) return <p role="alert" className="form-card__error">{error}</p>
  if (busy || saved) return <p role="status">{t(busy ? 'common.loading' : 'evaluation.saved')}</p>
  return null
}

function useEvaluationAction() {
  const { t } = useTranslation()
  const pending = useRef(false)
  const [busy, setBusy] = useState(false)
  const [saved, setSaved] = useState(false)
  const [error, setError] = useState<string>()
  async function run(operation: () => Promise<void>, showSaved = true) {
    if (pending.current) return
    pending.current = true
    setBusy(true)
    setSaved(false)
    setError(undefined)
    try {
      await operation()
      setSaved(showSaved)
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.problem?.title || t('evaluation.failed') : t('evaluation.failed'))
    } finally {
      pending.current = false
      setBusy(false)
    }
  }
  return { run, busy, saved, error }
}

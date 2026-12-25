import { useCallback, useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError, apiFetch } from '../../api/httpClient'
import { useApiRequest } from '../../api/useApiRequest'
import { LoadingPanel } from '../../components/LoadingPanel'
import { ScoreRanking, type OfficialRun } from './ScoreRanking'
import { TenderDate } from './TenderElements'

type Candidate = { bidId: string; supplierNameEn: string; supplierNameAr: string | null }
type Decision = { scoringRunId: string; winner: Candidate; reason: string; awardedAtUtc: string }
type Workspace = { run: OfficialRun | null; candidate: Candidate | null; decision: Decision | null; reviewerConflict?: boolean }

export function TenderAwardPanel({ entityId, tenderId }: { entityId: string; tenderId: string }) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const dialog = useRef<HTMLDialogElement>(null)
  const announcement = useRef<HTMLParagraphElement>(null)
  const focusDecision = useRef(false)
  const submitting = useRef(false)
  const [reason, setReason] = useState('')
  const [busy, setBusy] = useState(false)
  const [failed, setFailed] = useState(false)
  const path = `/api/entities/${entityId}/tenders/${tenderId}/award`
  const load = useCallback((signal: AbortSignal) => apiFetch<Workspace>(path, { signal }), [path])
  const { state, retry, updateData } = useApiRequest(load)
  const data = state.status === 'loaded' ? state.data : undefined
  const savedDecision = data?.decision
  useEffect(() => {
    if (!savedDecision || !focusDecision.current) return
    focusDecision.current = false
    announcement.current?.focus()
  }, [savedDecision])
  const displayName = (candidate: Candidate) =>
    i18n.language.startsWith('ar') ? candidate.supplierNameAr || candidate.supplierNameEn : candidate.supplierNameEn

  async function confirm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (state.status !== 'loaded' || !state.data.run || submitting.current || !reason.trim()) return
    submitting.current = true
    setBusy(true)
    setFailed(false)
    try {
      const decision = await apiFetch<Decision>(path, {
        method: 'POST', body: JSON.stringify({ scoringRunId: state.data.run.id, reason: reason.trim() }),
      })
      dialog.current?.close()
      focusDecision.current = true
      updateData(data => ({ ...data, decision }))
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 403) {
        dialog.current?.close()
        retry()
      } else {
        setFailed(true)
      }
    } finally {
      submitting.current = false
      setBusy(false)
    }
  }

  return <section className="tender-panel bid-panel" aria-labelledby={id}>
    <h2 id={id}>{t('awards.heading')}</h2>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <div>
      <p role="alert">{t('awards.loadFailed')}</p>
      <button type="button" className="btn btn--secondary" onClick={retry}>{t('common.retry')}</button>
    </div>}
    {data && !data.run && <p>{t('awards.waiting')}</p>}
    {data?.run && <ScoreRanking run={data.run} />}
    {data?.decision && <div>
      <p ref={announcement} tabIndex={-1} role="status" className="tender-success">{t('awards.recorded')}</p>
      <dl className="tender-review">
        <div><dt>{t('awards.winner')}</dt><dd><bdi>{displayName(data.decision.winner)}</bdi></dd></div>
        <div><dt>{t('awards.date')}</dt><dd><TenderDate value={data.decision.awardedAtUtc} exact /></dd></div>
      </dl>
      <p className="tender-description" dir="auto">{data.decision.reason}</p>
    </div>}
    {data?.run && !data.decision && !data.candidate && <p>{t('awards.tied')}</p>}
    {data?.candidate && !data.decision && <>
      <p>{t('awards.firstRanked')} <bdi>{displayName(data.candidate)}</bdi></p>
      {data.reviewerConflict && <p role="status">{t('awards.reviewerConflict')}</p>}
      {!data.reviewerConflict && <div><button type="button" className="btn btn--primary"
        onClick={() => { setFailed(false); dialog.current?.showModal() }}>{t('awards.action')}</button></div>}
      <dialog ref={dialog} className="draft-leave-dialog" aria-labelledby={`${id}-confirm`}
        onCancel={event => { if (submitting.current) event.preventDefault() }}>
        <h3 id={`${id}-confirm`}>{t('awards.confirm')}</h3>
        <p>{t('awards.confirmText')} <bdi>{displayName(data.candidate)}</bdi></p>
        <form className="bid-panel" onSubmit={event => void confirm(event)}>
          <label className="form-field" htmlFor={`${id}-reason`}>
            {t('awards.reason')}
            <textarea id={`${id}-reason`} className="form-field__input" dir="auto" value={reason} maxLength={2000}
              required disabled={busy} onChange={event => setReason(event.currentTarget.value)} />
          </label>
          {failed && <p className="form-card__error" role="alert">{t('awards.failed')}</p>}
          <div className="tender-actions">
            <button type="button" className="btn btn--secondary" disabled={busy}
              onClick={() => dialog.current?.close()}>{t('tenders.cancel')}</button>
            <button type="submit" className="btn btn--primary" disabled={busy || !reason.trim()}>
              {busy ? t('common.loading') : t('awards.action')}
            </button>
          </div>
        </form>
      </dialog>
    </>}
  </section>
}

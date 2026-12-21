import { useCallback, useId, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { apiFetch, ApiError } from '../../api/httpClient'
import { useApiRequest } from '../../api/useApiRequest'
import { LoadingPanel } from '../../components/LoadingPanel'
import { ScoreRanking, type OfficialRun } from './ScoreRanking'

export function OfficialScoringPanel({ entityId, tenderId, onRun, showRanking }: {
  entityId: string; tenderId: string; onRun: () => void; showRanking: boolean
}) {
  const { t } = useTranslation()
  const id = useId()
  const path = `/api/entities/${entityId}/tenders/${tenderId}/official-scoring`
  const load = useCallback((signal: AbortSignal) => apiFetch<{ run: OfficialRun | null }>(path, { signal }), [path])
  const { state, retry, updateData } = useApiRequest(load)
  const dialog = useRef<HTMLDialogElement>(null)
  const running = useRef(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const run = state.status === 'loaded' ? state.data.run : null

  async function calculate() {
    dialog.current?.close()
    if (running.current) return
    running.current = true
    setBusy(true)
    setError('')
    try {
      const result = await apiFetch<OfficialRun>(path, { method: 'POST' })
      updateData(() => ({ run: result }))
      onRun()
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 409 ? 'incomplete' : 'failed')
    } finally {
      setBusy(false)
      running.current = false
    }
  }

  if (run && !showRanking) return null

  return <section className="tender-panel bid-panel" aria-labelledby={id}>
    <h2 id={id}>{t('pricing.officialScoring')}</h2>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <div>
      <p role="alert">{t('pricing.scoringLoadFailed')}</p>
      <button type="button" className="btn btn--secondary" onClick={retry}>{t('common.retry')}</button>
    </div>}
    {state.status === 'loaded' && !run && <>
      <p>{t('pricing.scoringHint')}</p>
      <button type="button" className="btn btn--primary" disabled={busy}
        onClick={() => dialog.current?.showModal()}>{busy ? t('common.loading') : t('pricing.runScoring')}</button>
    </>}
    {run && <ScoreRanking run={run} />}
    {error && <p className="form-card__error" role="alert">{t(`pricing.${error}`)}</p>}
    <dialog ref={dialog} className="draft-leave-dialog" aria-labelledby={`${id}-confirm`}>
      <h3 id={`${id}-confirm`}>{t('pricing.runScoring')}</h3>
      <p>{t('pricing.confirmScoring')}</p>
      <div className="tender-actions">
        <button autoFocus type="button" className="btn btn--secondary"
          onClick={() => dialog.current?.close()}>{t('tenders.cancel')}</button>
        <button type="button" className="btn btn--primary" onClick={() => void calculate()}>{t('pricing.runScoring')}</button>
      </div>
    </dialog>
  </section>
}

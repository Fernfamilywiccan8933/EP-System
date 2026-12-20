import { useCallback, useId, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { apiFetch, ApiError } from '../../api/httpClient'
import { useApiRequest } from '../../api/useApiRequest'
import { LoadingPanel } from '../../components/LoadingPanel'
import { ScrollableTable } from '../../components/ScrollableTable'
import { RecordDetails } from '../../components/RecordDetails'
import { shortReference } from '../../components/shortReference'
import { TenderDate } from './TenderElements'

type Ranking = {
  bidId: string; rank: number; technicalScore: number; price: number; priceScore: number
  weightedTechnical: number; weightedPrice: number; totalScore: number
}
type OfficialRun = {
  id: string; runAtUtc: string; currency: string; technicalWeight: number; priceWeight: number
  ranking: Ranking[]; excludedBids: string[]
}

export function OfficialScoringPanel({ entityId, tenderId, onRun }: {
  entityId: string; tenderId: string; onRun: () => void
}) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const path = `/api/entities/${entityId}/tenders/${tenderId}/official-scoring`
  const load = useCallback((signal: AbortSignal) => apiFetch<{ run: OfficialRun | null }>(path, { signal }), [path])
  const { state, retry, updateData } = useApiRequest(load)
  const dialog = useRef<HTMLDialogElement>(null)
  const running = useRef(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const run = state.status === 'loaded' ? state.data.run : null
  const number = new Intl.NumberFormat(i18n.language, { maximumFractionDigits: 4 })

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
    {run && <>
      <p role="status">{t('pricing.scored')} <TenderDate value={run.runAtUtc} exact /></p>
      <p>{t('pricing.weight', { technical: number.format(run.technicalWeight), price: number.format(run.priceWeight) })}</p>
      <p>{t('pricing.excluded', { count: run.excludedBids.length, bids: number.format(run.excludedBids.length) })}</p>
      <h3 id={`${id}-ranking`}>{t('pricing.ranking')}</h3>
      <ScrollableTable labelledBy={`${id}-ranking`}>
        <table className="data-table">
          <thead><tr>{['rank', 'bid', 'technicalScore', 'total', 'priceScore', 'weightedTechnical', 'weightedPrice', 'totalScore']
            .map(column => <th scope="col" key={column}>{t(`pricing.${column}`)}</th>)}</tr></thead>
          <tbody>{run.ranking.map(row => <tr key={row.bidId}>
            <td>{number.format(row.rank)}</td><td>
              <bdi className="reference" dir="ltr">{shortReference(row.bidId)}</bdi>
              <RecordDetails recordId={row.bidId} />
            </td>
            <td>{number.format(row.technicalScore)}</td><td><bdi>{number.format(row.price)} {run.currency}</bdi></td>
            <td>{number.format(row.priceScore)}</td><td>{number.format(row.weightedTechnical)}</td>
            <td>{number.format(row.weightedPrice)}</td><td>{number.format(row.totalScore)}</td>
          </tr>)}</tbody>
        </table>
      </ScrollableTable>
    </>}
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

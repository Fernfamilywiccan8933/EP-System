import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { apiFetch } from '../api/httpClient'
import type { TenderPage } from '../api/tenderApi'
import { useApiRequest } from '../api/useApiRequest'
import { useAuth } from '../auth/AuthContext'
import { ForbiddenPanel } from '../components/ForbiddenPanel'
import { LoadingPanel } from '../components/LoadingPanel'
import { Pagination } from '../components/Pagination'
import { TenderDate } from './tenders/TenderElements'

type Notification = { tenderId: string; tenderTitleEn: string; tenderTitleAr: string; awardedAtUtc: string }

export function SupplierNotificationsPage() {
  const { capabilities } = useAuth()
  const supplierId = capabilities?.supplierOrganizationId
  return supplierId ? <AwardInbox key={supplierId} supplierId={supplierId} /> : <ForbiddenPanel />
}

function AwardInbox({ supplierId }: { supplierId: string }) {
  const { t, i18n } = useTranslation()
  const [page, setPage] = useState(1)
  const load = useCallback((signal: AbortSignal) =>
    apiFetch<TenderPage<Notification>>(`/api/supplier/organizations/${supplierId}/award-notifications?page=${page}`, { signal }),
  [page, supplierId])
  const { state, retry } = useApiRequest(load)

  return <section className="page">
    <h1 className="page__title">{t('awards.notifications')}</h1>
    {state.status === 'loading' && <LoadingPanel />}
    {state.status === 'failed' && <div className="state-panel">
      <p role="alert">{t('awards.notificationFailed')}</p>
      <button type="button" className="btn btn--secondary" onClick={retry}>{t('common.retry')}</button>
    </div>}
    {state.status === 'loaded' && (state.data.items.length ? <ul className="feed panel">
      {state.data.items.map(item => <li key={item.tenderId}>
        <div>
          <strong>{t('awards.won')}</strong>
          <small><bdi>{i18n.language.startsWith('ar') ? item.tenderTitleAr : item.tenderTitleEn}</bdi></small>
        </div>
        <TenderDate value={item.awardedAtUtc} />
      </li>)}
    </ul> : <p>{t('awards.noNotifications')}</p>)}
    <Pagination label={t('awards.notifications')} page={page} onPageChange={setPage}
      pending={state.status === 'loading'} hasNext={state.status === 'loaded' && state.data.hasNextPage} />
  </section>
}

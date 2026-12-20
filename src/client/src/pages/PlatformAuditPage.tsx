import { useCallback, useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { listPlatformAuditLogs } from '../api/platformAuditApi'
import { ApiError } from '../api/httpClient'
import { useApiRequest } from '../api/useApiRequest'
import { LoadingPanel } from '../components/LoadingPanel'
import { AuditResource } from '../components/AuditResource'
import { Pagination } from '../components/Pagination'
import { RecordDetails } from '../components/RecordDetails'
import { ScrollableTable } from '../components/ScrollableTable'

export function PlatformAuditPage() {
  const { t, i18n } = useTranslation()
  const headingId = useId()
  const [page, setPage] = useState(1)
  const load = useCallback((signal: AbortSignal) => listPlatformAuditLogs(page, 50, signal), [page])
  const { state, retry } = useApiRequest(load)
  const data = state.status === 'loaded' ? state.data : undefined
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : undefined

  const formatDate = new Intl.DateTimeFormat(i18n.language, { dateStyle: 'medium', timeStyle: 'medium', timeZone: 'UTC' })

  return (
    <section className="page">
      <h1 id={headingId} className="page__title">{t('platform.audit.title')}</h1>
      {state.status === 'loading' && <LoadingPanel />}
      {state.status === 'failed' && (
        <div className="state-panel">
          <p className="form-card__error" role="alert">
            {state.error instanceof ApiError ? state.error.message : t('platform.audit.loadFailed')}
          </p>
          <button className="btn btn--secondary" type="button" onClick={retry}>{t('common.retry')}</button>
        </div>
      )}
      {data && <ScrollableTable labelledBy={headingId}>
        <table className="data-table data-table--scroll">
          <thead>
            <tr>
              <th scope="col">{t('platform.audit.occurredAt')}</th>
              <th scope="col">{t('platform.audit.action')}</th>
              <th scope="col">{t('platform.audit.resource')}</th>
            </tr>
          </thead>
          <tbody>
            {!data.items.length && <tr><td colSpan={3}>{t('command.noActivity')}</td></tr>}
            {data.items.map((row) => (
              <tr key={row.id}>
                <td><time dateTime={row.occurredAtUtc}>{formatDate.format(new Date(row.occurredAtUtc))}</time></td>
                <td className="data-table__wrap-text">
                  {t('command.events.' + row.action, { defaultValue: t('platform.audit.unknownEvent') })}
                </td>
                <td className="data-table__wrap-text">
                  <AuditResource row={row} />
                  <RecordDetails recordId={row.resourceId} eventCode={row.action} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </ScrollableTable>}
      <Pagination label={t('platform.audit.pagination')} page={data?.page ?? page} totalPages={totalPages}
        hasNext={totalPages !== undefined && page < totalPages} pending={state.status === 'loading'} onPageChange={setPage} />
    </section>
  )
}

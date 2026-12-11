import { useCallback, useEffect, useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { listPlatformAuditLogs } from '../api/platformAuditApi'
import type { PlatformAuditLogResponse } from '../api/types'
import { ApiError } from '../api/httpClient'
import { LoadingPanel } from '../components/LoadingPanel'
import { ScrollableTable } from '../components/ScrollableTable'

export function PlatformAuditPage() {
  const { t, i18n } = useTranslation()
  const headingId = useId()
  const [rows, setRows] = useState<PlatformAuditLogResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const page = await listPlatformAuditLogs()
      setRows(page.items)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.audit.loadFailed'))
    } finally {
      setLoading(false)
    }
  }, [t])

  useEffect(() => {
    void load()
  }, [load])

  if (loading) {
    return <LoadingPanel />
  }

  const formatDate = new Intl.DateTimeFormat(i18n.language, { dateStyle: 'medium', timeStyle: 'medium', timeZone: 'UTC' })

  return (
    <section className="page">
      <h1 id={headingId} className="page__title">{t('platform.audit.title')}</h1>
      {error ? (
        <p className="form-card__error" role="alert">
          {error}
        </p>
      ) : null}
      <ScrollableTable labelledBy={headingId}>
        <table className="data-table data-table--scroll">
          <thead>
            <tr>
              <th scope="col">{t('platform.audit.occurredAt')}</th>
              <th scope="col">{t('platform.audit.action')}</th>
              <th scope="col">{t('platform.audit.resource')}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.id}>
                <td><time dateTime={row.occurredAtUtc}>{formatDate.format(new Date(row.occurredAtUtc))}</time></td>
                <td className="data-table__wrap-text"><bdi dir="ltr">{row.action}</bdi></td>
                <td className="data-table__wrap-text">
                  <bdi dir="ltr">{row.resourceType}</bdi>
                  {row.resourceId ? <bdi dir="ltr" className="text-muted data-table__secondary">{row.resourceId}</bdi> : null}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </ScrollableTable>
    </section>
  )
}

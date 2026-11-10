import { useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { listPlatformAuditLogs } from '../api/platformAuditApi'
import type { PlatformAuditLogResponse } from '../api/types'
import { ApiError } from '../api/httpClient'
import { LoadingPanel } from '../components/LoadingPanel'

export function PlatformAuditPage() {
  const { t } = useTranslation()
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

  return (
    <section>
      <h1>{t('platform.audit.title')}</h1>
      {error ? (
        <p className="form-error" role="alert">
          {error}
        </p>
      ) : null}
      <table className="data-table">
        <thead>
          <tr>
            <th>{t('platform.audit.occurredAt')}</th>
            <th>{t('platform.audit.action')}</th>
            <th>{t('platform.audit.resource')}</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.id}>
              <td>{new Date(row.occurredAtUtc).toLocaleString()}</td>
              <td>{row.action}</td>
              <td>
                {row.resourceType}
                {row.resourceId ? ` / ${row.resourceId}` : ''}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

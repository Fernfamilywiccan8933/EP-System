import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/httpClient'
import {
  createCrossEntityGrant,
  listCrossEntityGrants,
  listGovernmentEntities,
  revokeCrossEntityGrant,
} from '../api/platformApi'
import type { CrossEntityGrantResponse, GovernmentEntityResponse } from '../api/types'
import { LoadingPanel } from '../components/LoadingPanel'

const GRANT_SCOPE = 'OperationalReport'

export function CrossEntityGrantsPage() {
  const { t } = useTranslation()
  const [grants, setGrants] = useState<CrossEntityGrantResponse[]>([])
  const [entities, setEntities] = useState<GovernmentEntityResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [sourceId, setSourceId] = useState('')
  const [targetId, setTargetId] = useState('')
  const [creating, setCreating] = useState(false)

  const entityName = (id: string) => {
    const entity = entities.find((item) => item.id === id)
    if (!entity) {
      return id
    }
    return `${entity.code} (${entity.nameEn})`
  }

  const load = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const [grantRows, entityRows] = await Promise.all([
        listCrossEntityGrants(),
        listGovernmentEntities(),
      ])
      setGrants(grantRows)
      setEntities(entityRows)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.grants.loadFailed'))
    } finally {
      setLoading(false)
    }
  }, [t])

  useEffect(() => {
    void load()
  }, [load])

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    setCreating(true)
    setError(null)
    try {
      await createCrossEntityGrant({
        sourceGovernmentEntityId: sourceId,
        targetGovernmentEntityId: targetId,
        scope: GRANT_SCOPE,
      })
      setSourceId('')
      setTargetId('')
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.grants.createFailed'))
    } finally {
      setCreating(false)
    }
  }

  const handleRevoke = async (id: string) => {
    setError(null)
    try {
      await revokeCrossEntityGrant(id)
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.grants.revokeFailed'))
    }
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 className="page__title">{t('platform.grants.title')}</h1>
      <p className="page__lead">{t('platform.grants.description')}</p>

      {error ? (
        <p className="form-card__error" role="alert">
          {error}
        </p>
      ) : null}

      <form className="form-card" onSubmit={(e) => void handleCreate(e)}>
        <h2 className="form-card__heading">{t('platform.grants.createHeading')}</h2>
        <div className="form-grid">
          <div className="form-field">
            <label className="form-field__label" htmlFor="grant-source">
              {t('platform.grants.sourceEntity')}
            </label>
            <select
              id="grant-source"
              className="form-field__input"
              value={sourceId}
              onChange={(e) => setSourceId(e.target.value)}
              required
            >
              <option value="">{t('platform.grants.selectPlaceholder')}</option>
              {entities.map((entity) => (
                <option key={entity.id} value={entity.id}>
                  {entity.code} — {entity.nameEn}
                </option>
              ))}
            </select>
          </div>
          <div className="form-field">
            <label className="form-field__label" htmlFor="grant-target">
              {t('platform.grants.targetEntity')}
            </label>
            <select
              id="grant-target"
              className="form-field__input"
              value={targetId}
              onChange={(e) => setTargetId(e.target.value)}
              required
            >
              <option value="">{t('platform.grants.selectPlaceholder')}</option>
              {entities.map((entity) => (
                <option key={entity.id} value={entity.id}>
                  {entity.code} — {entity.nameEn}
                </option>
              ))}
            </select>
          </div>
        </div>
        <p className="page__meta">{t('platform.grants.scopeNote', { scope: GRANT_SCOPE })}</p>
        <button type="submit" className="btn btn--primary" disabled={creating}>
          {creating ? t('common.loading') : t('platform.grants.createAction')}
        </button>
      </form>

      <div className="data-table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">{t('platform.grants.sourceEntity')}</th>
              <th scope="col">{t('platform.grants.targetEntity')}</th>
              <th scope="col">{t('platform.grants.scope')}</th>
              <th scope="col">{t('common.actions')}</th>
            </tr>
          </thead>
          <tbody>
            {grants.length === 0 ? (
              <tr>
                <td colSpan={4}>{t('platform.grants.empty')}</td>
              </tr>
            ) : (
              grants.map((grant) => (
                <tr key={grant.id}>
                  <td>{entityName(grant.sourceGovernmentEntityId)}</td>
                  <td>{entityName(grant.targetGovernmentEntityId)}</td>
                  <td>{grant.scope}</td>
                  <td>
                    <button
                      type="button"
                      className="btn btn--secondary"
                      onClick={() => void handleRevoke(grant.id)}
                    >
                      {t('platform.grants.revokeAction')}
                    </button>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </section>
  )
}

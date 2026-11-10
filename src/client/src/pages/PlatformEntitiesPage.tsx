import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/httpClient'
import { Permissions } from '../api/permissions'
import {
  createGovernmentEntity,
  listGovernmentEntities,
  updateGovernmentEntity,
} from '../api/platformApi'
import type { GovernmentEntityResponse } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { LoadingPanel } from '../components/LoadingPanel'

export function PlatformEntitiesPage() {
  const { t, i18n } = useTranslation()
  const { hasPermission } = useAuth()
  const [entities, setEntities] = useState<GovernmentEntityResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [code, setCode] = useState('')
  const [nameEn, setNameEn] = useState('')
  const [nameAr, setNameAr] = useState('')
  const [creating, setCreating] = useState(false)

  const canCreate = hasPermission(Permissions.platformEntitiesCreate)
  const canSuspend = hasPermission(Permissions.platformEntitiesSuspend)

  const displayName = (entity: GovernmentEntityResponse) =>
    i18n.language === 'ar' ? entity.nameAr || entity.nameEn : entity.nameEn || entity.nameAr

  const load = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const rows = await listGovernmentEntities()
      setEntities(rows)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.entities.loadFailed'))
    } finally {
      setLoading(false)
    }
  }, [t])

  useEffect(() => {
    void load()
  }, [load])

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    if (!canCreate) {
      return
    }
    setCreating(true)
    setError(null)
    try {
      await createGovernmentEntity({
        code: code.trim(),
        nameEn: nameEn.trim(),
        nameAr: nameAr.trim(),
      })
      setCode('')
      setNameEn('')
      setNameAr('')
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.entities.createFailed'))
    } finally {
      setCreating(false)
    }
  }

  const handleSuspend = async (id: string) => {
    if (!canSuspend) {
      return
    }
    setError(null)
    try {
      await updateGovernmentEntity(id, { status: 'Suspended' })
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('platform.entities.suspendFailed'))
    }
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 className="page__title">{t('platform.entities.title')}</h1>
      <p className="page__lead">{t('platform.entities.description')}</p>

      {error ? (
        <p className="form-card__error" role="alert">
          {error}
        </p>
      ) : null}

      {canCreate ? (
        <form className="form-card form-card--inline" onSubmit={(e) => void handleCreate(e)}>
          <h2 className="form-card__heading">{t('platform.entities.createHeading')}</h2>
          <div className="form-grid">
            <div className="form-field">
              <label className="form-field__label" htmlFor="entity-code">
                {t('platform.entities.code')}
              </label>
              <input
                id="entity-code"
                className="form-field__input"
                value={code}
                onChange={(e) => setCode(e.target.value)}
                required
              />
            </div>
            <div className="form-field">
              <label className="form-field__label" htmlFor="entity-name-en">
                {t('platform.entities.nameEn')}
              </label>
              <input
                id="entity-name-en"
                className="form-field__input"
                value={nameEn}
                onChange={(e) => setNameEn(e.target.value)}
                required
              />
            </div>
            <div className="form-field">
              <label className="form-field__label" htmlFor="entity-name-ar">
                {t('platform.entities.nameAr')}
              </label>
              <input
                id="entity-name-ar"
                className="form-field__input"
                value={nameAr}
                onChange={(e) => setNameAr(e.target.value)}
                required
                dir="rtl"
              />
            </div>
          </div>
          <button type="submit" className="btn btn--primary" disabled={creating}>
            {creating ? t('common.loading') : t('platform.entities.createAction')}
          </button>
        </form>
      ) : null}

      <div className="data-table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">{t('platform.entities.code')}</th>
              <th scope="col">{t('platform.entities.name')}</th>
              <th scope="col">{t('platform.entities.status')}</th>
              {canSuspend ? <th scope="col">{t('common.actions')}</th> : null}
            </tr>
          </thead>
          <tbody>
            {entities.length === 0 ? (
              <tr>
                <td colSpan={canSuspend ? 4 : 3}>{t('platform.entities.empty')}</td>
              </tr>
            ) : (
              entities.map((entity) => (
                <tr key={entity.id}>
                  <td>{entity.code}</td>
                  <td>{displayName(entity)}</td>
                  <td>{entity.status}</td>
                  {canSuspend ? (
                    <td>
                      {entity.status === 'Active' ? (
                        <button
                          type="button"
                          className="btn btn--secondary"
                          onClick={() => void handleSuspend(entity.id)}
                        >
                          {t('platform.entities.suspendAction')}
                        </button>
                      ) : (
                        <span className="text-muted">{t('platform.entities.alreadySuspended')}</span>
                      )}
                    </td>
                  ) : null}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </section>
  )
}

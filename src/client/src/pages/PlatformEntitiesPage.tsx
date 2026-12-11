import { Fragment, type FormEvent, useCallback, useEffect, useState } from 'react'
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
import { AdminActionSuccess, AdminRowAction } from '../components/AdminRowAction'
import { LoadingPanel } from '../components/LoadingPanel'
import { useAdminRowAction } from '../components/useAdminRowAction'

export function PlatformEntitiesPage() {
  const { t, i18n } = useTranslation()
  const { hasPermission } = useAuth()
  const { headingRef, ...action } = useAdminRowAction<string>()
  const [entities, setEntities] = useState<GovernmentEntityResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<{ key: string; detail?: string } | null>(null)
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
      setError({ key: 'platform.entities.loadFailed', detail: err instanceof ApiError ? err.message : undefined })
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    void load()
  }, [load])

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    if (!canCreate || creating || action.selection) {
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
      setError({ key: 'platform.entities.createFailed', detail: err instanceof ApiError ? err.message : undefined })
    } finally {
      setCreating(false)
    }
  }

  async function suspend(id: string) {
    const updated = await updateGovernmentEntity(id, { status: 'Suspended' })
    setEntities((rows) => rows.map((entity) => entity.id === id ? updated : entity))
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 ref={headingRef} className="page__title" tabIndex={-1}>{t('platform.entities.title')}</h1>
      <p className="page__lead">{t('platform.entities.description')}</p>

      {error ? (
        <p className="form-card__error" role="alert">
          {error.detail ?? t(error.key)}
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
          <button type="submit" className="btn btn--primary" disabled={creating || action.selection !== null}>
            {creating ? t('common.loading') : t('platform.entities.createAction')}
          </button>
        </form>
      ) : null}

      <AdminActionSuccess message={action.success} />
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
              entities.map((entity) => {
                const selected = canSuspend && action.selection === entity.id
                return (
                  <Fragment key={entity.id}>
                    <tr>
                      <td><bdi>{entity.code}</bdi></td>
                      <th scope="row" className="admin-row-label"><bdi>{displayName(entity)}</bdi></th>
                      <td>{t(`adminActions.status.${entity.status}`, { defaultValue: entity.status })}</td>
                      {canSuspend ? (
                        <td>
                          {entity.status === 'Active' ? (
                            <button type="button" className="btn btn--secondary" disabled={creating || action.selection !== null}
                              aria-expanded={selected} aria-controls={selected ? action.panelId : undefined}
                              onClick={(event) => action.open(entity.id, event.currentTarget)}>
                              {t('platform.entities.suspendAction')}
                            </button>
                          ) : null}
                        </td>
                      ) : null}
                    </tr>
                    {selected ? (
                      <tr className="admin-row-panel-row">
                        <td colSpan={4}>
                          <AdminRowAction id={action.panelId} title={t('platform.entities.suspendHeading')}
                            confirmLabel={t('platform.entities.suspendAction')} busy={action.phase === 'pending'} destructive
                            error={action.phase === 'failed' ? t('platform.entities.suspendFailed') : undefined}
                            onCancel={action.cancel} onConfirm={() => action.submit(() => suspend(entity.id), 'platform.entities.suspended')}>
                            <dl className="admin-action-details">
                              <div><dt>{t('platform.entities.name')}</dt><dd><bdi>{displayName(entity)}</bdi></dd></div>
                              <div><dt>{t('platform.entities.code')}</dt><dd><bdi>{entity.code}</bdi></dd></div>
                            </dl>
                            <p>{t('platform.entities.suspendDescription')}</p>
                          </AdminRowAction>
                        </td>
                      </tr>
                    ) : null}
                  </Fragment>
                )
              })
            )}
          </tbody>
        </table>
      </div>
    </section>
  )
}

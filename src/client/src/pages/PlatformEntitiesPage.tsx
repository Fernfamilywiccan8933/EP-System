import { StatusBadge } from '../components/StatusBadge'
import { Fragment, type FormEvent, useCallback, useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/httpClient'
import { Permissions } from '../api/permissions'
import {
  createGovernmentEntity,
  listGovernmentEntityPage,
  updateGovernmentEntity,
} from '../api/platformApi'
import type { GovernmentEntityResponse } from '../api/types'
import { useApiRequest } from '../api/useApiRequest'
import { useAuth } from '../auth/AuthContext'
import { AdminActionSuccess, AdminRowAction } from '../components/AdminRowAction'
import { LoadingPanel } from '../components/LoadingPanel'
import { Pagination } from '../components/Pagination'
import { ScrollableTable } from '../components/ScrollableTable'
import { useAdminRowAction } from '../components/useAdminRowAction'

export function PlatformEntitiesPage() {
  const { t, i18n } = useTranslation()
  const { hasPermission } = useAuth()
  const { headingRef, ...action } = useAdminRowAction<string>()
  const headingId = useId()
  const [view, setView] = useState({ page: 1, search: '' })
  const { page, search } = view
  const searchTerm = search.trim()
  const load = useCallback((signal: AbortSignal) => listGovernmentEntityPage(page, searchTerm, signal), [page, searchTerm])
  const { state, retry, updateData } = useApiRequest(load)
  const [createError, setCreateError] = useState<string | null>(null)
  const [code, setCode] = useState('')
  const [nameEn, setNameEn] = useState('')
  const [nameAr, setNameAr] = useState('')
  const [creating, setCreating] = useState(false)

  const canCreate = hasPermission(Permissions.platformEntitiesCreate)
  const canChangeStatus = hasPermission(Permissions.platformEntitiesSuspend)
  const interacting = creating || action.selection !== null

  const displayName = (entity: GovernmentEntityResponse) =>
    i18n.language === 'ar' ? entity.nameAr || entity.nameEn : entity.nameEn || entity.nameAr

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    if (!canCreate || creating || action.selection) {
      return
    }
    setCreating(true)
    setCreateError(null)
    try {
      await createGovernmentEntity({
        code: code.trim(),
        nameEn: nameEn.trim(),
        nameAr: nameAr.trim(),
      })
      setCode('')
      setNameEn('')
      setNameAr('')
      retry()
    } catch (err) {
      setCreateError(err instanceof ApiError ? err.message : t('platform.entities.createFailed'))
    } finally {
      setCreating(false)
    }
  }

  async function changeStatus(id: string, status: 'Active' | 'Suspended') {
    const updated = await updateGovernmentEntity(id, { status })
    updateData((data) => ({ ...data, items: data.items.map((entity) => entity.id === id ? updated : entity) }))
  }

  const result = state.status === 'loaded' ? state.data : undefined

  return (
    <section className="page">
      <h1 ref={headingRef} id={headingId} className="page__title" tabIndex={-1}>{t('platform.entities.title')}</h1>
      <p className="page__lead">{t('platform.entities.description')}</p>

      {createError && <p className="form-card__error" role="alert">{createError}</p>}

      {canCreate ? (
        <form className="form-card form-card--inline" onSubmit={(e) => void handleCreate(e)}>
          <h2 className="form-card__heading">{t('platform.entities.createHeading')}</h2>
          <div className="form-grid">
            <div className="form-field">
              <label className="form-field__label" htmlFor="entity-code">
                {t('platform.entities.code')}
              </label>
              <input
                id="entity-code" dir="ltr"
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
                id="entity-name-en" dir="ltr"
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
      <div className="form-field entity-search">
        <label className="form-field__label" htmlFor="entity-search">{t('platform.entities.search')}</label>
        <input id="entity-search" type="search" className="form-field__input" dir="auto" value={search}
          disabled={interacting} onChange={(event) => setView({ page: 1, search: event.target.value })} />
      </div>
      {state.status === 'loading' && <LoadingPanel />}
      {state.status === 'failed' && (
        <div className="state-panel">
          <p className="form-card__error" role="alert">
            {state.error instanceof ApiError ? state.error.message : t('platform.entities.loadFailed')}
          </p>
          <button type="button" className="btn btn--secondary" onClick={retry}>{t('common.retry')}</button>
        </div>
      )}
      {result && <ScrollableTable labelledBy={headingId}>
        <table className="data-table data-table--scroll">
          <thead>
            <tr>
              <th scope="col">{t('platform.entities.code')}</th>
              <th scope="col">{t('platform.entities.name')}</th>
              <th scope="col">{t('platform.entities.status')}</th>
              {canChangeStatus ? <th scope="col">{t('common.actions')}</th> : null}
            </tr>
          </thead>
          <tbody>
            {result.items.length === 0 ? (
              <tr>
                <td colSpan={canChangeStatus ? 4 : 3}>{t('platform.entities.empty')}</td>
              </tr>
            ) : (
              result.items.map((entity) => {
                const selected = canChangeStatus && action.selection === entity.id
                const reactivating = entity.status === 'Suspended'
                const statusAction = reactivating ? 'reactivate' : 'suspend'
                const actionLabel = t(`platform.entities.${statusAction}Action`)
                return (
                  <Fragment key={entity.id}>
                    <tr>
                      <td className="data-table__wrap-text"><bdi className="reference" dir="ltr">{entity.code}</bdi></td>
                      <th scope="row" className="admin-row-label data-table__wrap-text"><bdi>{displayName(entity)}</bdi></th>
                      <td><StatusBadge status={entity.status} /></td>
                      {canChangeStatus ? (
                        <td>
                          {entity.status === 'Active' || reactivating ? (
                            <button key={entity.status} type="button" className="btn btn--secondary" disabled={interacting}
                              aria-expanded={selected} aria-controls={selected ? action.panelId : undefined}
                              onClick={(event) => action.open(entity.id, event.currentTarget)}>
                              {actionLabel}
                            </button>
                          ) : null}
                        </td>
                      ) : null}
                    </tr>
                    {selected ? (
                      <tr className="admin-row-panel-row">
                        <td colSpan={4}>
                          <AdminRowAction id={action.panelId} title={t(`platform.entities.${statusAction}Heading`)}
                            confirmLabel={actionLabel} busy={action.phase === 'pending'} destructive={!reactivating}
                            error={action.phase === 'failed' ? t(`platform.entities.${statusAction}Failed`) : undefined}
                            onCancel={action.cancel} onConfirm={() => action.submit(
                              () => changeStatus(entity.id, reactivating ? 'Active' : 'Suspended'),
                              reactivating ? 'platform.entities.reactivated' : 'platform.entities.suspended',
                            )}>
                            <dl className="admin-action-details">
                              <div><dt>{t('platform.entities.name')}</dt><dd><bdi>{displayName(entity)}</bdi></dd></div>
                              <div><dt>{t('platform.entities.code')}</dt><dd><bdi>{entity.code}</bdi></dd></div>
                            </dl>
                            <p>{t(`platform.entities.${statusAction}Description`)}</p>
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
      </ScrollableTable>}
      <Pagination label={t('platform.entities.pagination')} page={page} hasNext={result?.hasNextPage ?? false}
        pending={interacting || state.status === 'loading'} onPageChange={(next) => setView({ search, page: next })} />
    </section>
  )
}

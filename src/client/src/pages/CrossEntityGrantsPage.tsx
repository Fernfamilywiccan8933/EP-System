import { ScrollableTable } from '../components/ScrollableTable'
import { RecordDetails } from '../components/RecordDetails'
import { shortReference } from '../components/shortReference'
import { Fragment, type FormEvent, useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/httpClient'
import {
  createCrossEntityGrant,
  listCrossEntityGrants,
  listGovernmentEntities,
  revokeCrossEntityGrant,
} from '../api/platformApi'
import type { CrossEntityGrantResponse, GovernmentEntityResponse } from '../api/types'
import { AdminActionSuccess, AdminRowAction } from '../components/AdminRowAction'
import { LoadingPanel } from '../components/LoadingPanel'
import { useAdminRowAction } from '../components/useAdminRowAction'

const GRANT_SCOPE = 'OperationalReport'

async function listOrganizations() {
  const organizations: GovernmentEntityResponse[] = []
  const pageSize = 100
  for (let page = 1; ; page++) {
    const rows = await listGovernmentEntities(page, pageSize)
    organizations.push(...rows)
    if (rows.length < pageSize) return organizations
  }
}

export function CrossEntityGrantsPage() {
  const { t, i18n } = useTranslation()
  const { headingRef, ...action } = useAdminRowAction<string>()
  const [grants, setGrants] = useState<CrossEntityGrantResponse[]>([])
  const [entities, setEntities] = useState<GovernmentEntityResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<{ key: string; detail?: string } | null>(null)
  const [sourceId, setSourceId] = useState('')
  const [targetId, setTargetId] = useState('')
  const [creating, setCreating] = useState(false)
  const organizations = new Map(entities.map((entity) => [entity.id, entity]))

  const entityName = (id: string) => {
    const entity = organizations.get(id)
    if (!entity) {
      return t('common.organizationReference', { reference: shortReference(id) })
    }
    const name = i18n.language === 'ar' ? entity.nameAr || entity.nameEn : entity.nameEn || entity.nameAr
    return `${entity.code} (${name})`
  }
  const scopeName = (scope: string) => t(`platform.grants.scopes.${scope}`, { defaultValue: scope })

  const load = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const [grantRows, entityRows] = await Promise.all([
        listCrossEntityGrants(),
        listOrganizations(),
      ])
      setGrants(grantRows)
      setEntities(entityRows)
    } catch (err) {
      setError({ key: 'platform.grants.loadFailed', detail: err instanceof ApiError ? err.message : undefined })
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    void load()
  }, [load])

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    if (creating || action.selection) return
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
      setError({ key: 'platform.grants.createFailed', detail: err instanceof ApiError ? err.message : undefined })
    } finally {
      setCreating(false)
    }
  }

  async function revoke(id: string) {
    await revokeCrossEntityGrant(id)
    setGrants((rows) => rows.filter((grant) => grant.id !== id))
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 id="admin-heading" ref={headingRef} className="page__title" tabIndex={-1}>{t('platform.grants.title')}</h1>
      <p className="page__lead">{t('platform.grants.description')}</p>

      {error ? (
        <p className="form-card__error" role="alert">
          {error.detail ?? t(error.key)}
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
                  {entityName(entity.id)}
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
                  {entityName(entity.id)}
                </option>
              ))}
            </select>
          </div>
        </div>
        <p className="page__meta">{t('platform.grants.scopeNote', { scope: scopeName(GRANT_SCOPE) })}</p>
        <button type="submit" className="btn btn--primary" disabled={creating || action.selection !== null}>
          {creating ? t('common.loading') : t('platform.grants.createAction')}
        </button>
      </form>

      <AdminActionSuccess message={action.success} />
      <ScrollableTable labelledBy="admin-heading">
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
              grants.map((grant) => {
                const selected = action.selection === grant.id
                const source = entityName(grant.sourceGovernmentEntityId)
                const target = entityName(grant.targetGovernmentEntityId)
                const scope = scopeName(grant.scope)
                return (
                  <Fragment key={grant.id}>
                    <tr>
                      <td><bdi>{source}</bdi>
                        {!organizations.has(grant.sourceGovernmentEntityId) && <RecordDetails recordId={grant.sourceGovernmentEntityId} />}
                      </td>
                      <td><bdi>{target}</bdi>
                        {!organizations.has(grant.targetGovernmentEntityId) && <RecordDetails recordId={grant.targetGovernmentEntityId} />}
                      </td>
                      <td>{scope}</td>
                      <td>
                        <button type="button" className="btn btn--secondary" disabled={creating || action.selection !== null}
                          aria-expanded={selected} aria-controls={selected ? action.panelId : undefined}
                          onClick={(event) => action.open(grant.id, event.currentTarget)}>
                          {t('platform.grants.revokeAction')}
                        </button>
                      </td>
                    </tr>
                    {selected ? (
                      <tr className="admin-row-panel-row">
                        <td colSpan={4}>
                          <AdminRowAction id={action.panelId} title={t('platform.grants.revokeHeading')}
                            confirmLabel={t('platform.grants.revokeAction')} busy={action.phase === 'pending'} destructive
                            error={action.phase === 'failed' ? t('platform.grants.revokeFailed') : undefined}
                            onCancel={action.cancel} onConfirm={() => action.submit(() => revoke(grant.id), 'platform.grants.revoked')}>
                            <dl className="admin-action-details">
                              <div><dt>{t('platform.grants.sourceEntity')}</dt><dd><bdi>{source}</bdi></dd></div>
                              <div><dt>{t('platform.grants.targetEntity')}</dt><dd><bdi>{target}</bdi></dd></div>
                              <div><dt>{t('platform.grants.scope')}</dt><dd>{scope}</dd></div>
                            </dl>
                            <p>{t('platform.grants.revokeDescription')}</p>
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
      </ScrollableTable>
    </section>
  )
}

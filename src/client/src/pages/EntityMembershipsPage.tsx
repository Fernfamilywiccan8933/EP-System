import { ScrollableTable } from '../components/ScrollableTable'
import { StatusBadge } from '../components/StatusBadge'
import { Fragment, type FormEvent, useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ENTITY_MEMBERSHIP_ROLES } from '../api/permissions'
import {
  createEntityMembership,
  listEntityMemberships,
  replaceEntityMembershipRoles,
  revokeEntityMembership,
} from '../api/entityApi'
import type { EntityMembershipResponse } from '../api/types'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { AdminActionSuccess, AdminRowAction } from '../components/AdminRowAction'
import { ForbiddenPanel } from '../components/ForbiddenPanel'
import { LoadingPanel } from '../components/LoadingPanel'
import { useAdminRowAction } from '../components/useAdminRowAction'

type MembershipAction = { id: string; kind: 'roles' | 'revoke' }

function toggleRole(roles: string[], role: string) {
  return roles.includes(role) ? roles.filter((item) => item !== role) : [...roles, role]
}

function MembershipRoleFields({ roles, selected, onChange, disabled }: {
  roles: readonly string[]; selected: string[]; onChange: (role: string) => void; disabled?: boolean
}) {
  const { t } = useTranslation()
  return (
    <fieldset className="role-picker" disabled={disabled}>
      <legend>{t('entity.memberships.roles')}</legend>
      <div className="role-picker__options">
        {roles.map((role) => (
          <label key={role} className="role-picker__option">
            <input type="checkbox" checked={selected.includes(role)} onChange={() => onChange(role)} />
            <span>{t(`roles.${role}`, { defaultValue: role })}</span>
          </label>
        ))}
      </div>
    </fieldset>
  )
}

export function EntityMembershipsPage() {
  const { t } = useTranslation()
  const { capabilities } = useAuth()
  const entityId = capabilities?.activeGovernmentEntityId
  if (!entityId) return <ForbiddenPanel message={t('entity.memberships.requiresContext')} />
  return <EntityMemberships key={entityId} entityId={entityId} />
}

function EntityMemberships({ entityId }: { entityId: string }) {
  const { t, i18n } = useTranslation()
  const { headingRef, ...action } = useAdminRowAction<MembershipAction>()

  const [memberships, setMemberships] = useState<EntityMembershipResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<{ key: string; detail?: string } | null>(null)
  const [email, setEmail] = useState('')
  const [selectedRoles, setSelectedRoles] = useState<string[]>(['ProcurementOfficer'])
  const [creating, setCreating] = useState(false)
  const [draftRoles, setDraftRoles] = useState<string[]>([])

  const load = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const rows = await listEntityMemberships(entityId)
      setMemberships(rows)
    } catch (err) {
      setError({ key: 'entity.memberships.loadFailed', detail: err instanceof ApiError ? err.message : undefined })
    } finally {
      setLoading(false)
    }
  }, [entityId])

  useEffect(() => {
    void load()
  }, [load])

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    if (creating || action.selection) return
    setCreating(true)
    setError(null)
    try {
      await createEntityMembership(entityId, {
        email: email.trim(),
        roles: selectedRoles,
      })
      setEmail('')
      await load()
    } catch (err) {
      setError({ key: 'entity.memberships.createFailed', detail: err instanceof ApiError ? err.message : undefined })
    } finally {
      setCreating(false)
    }
  }

  async function revoke(membershipId: string) {
    await revokeEntityMembership(entityId, membershipId)
    setMemberships((rows) => rows.map((member) => member.id === membershipId
      ? { ...member, status: 'Revoked', roles: [] } : member))
  }

  async function saveRoles(membershipId: string) {
    const updated = await replaceEntityMembershipRoles(entityId, membershipId, draftRoles)
    setMemberships((rows) => rows.map((member) => member.id === membershipId ? updated : member))
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 id="admin-heading" ref={headingRef} className="page__title" tabIndex={-1}>{t('entity.memberships.title')}</h1>
      <p className="page__lead">{t('entity.memberships.description')}</p>

      {error ? (
        <p className="form-card__error" role="alert">
          {error.detail ?? t(error.key)}
        </p>
      ) : null}

      <form className="form-card" onSubmit={(e) => void handleCreate(e)}>
        <h2 className="form-card__heading">{t('entity.memberships.addHeading')}</h2>
        <div className="form-field">
          <label className="form-field__label" htmlFor="member-email">
            {t('entity.memberships.email')}
          </label>
          <input
            id="member-email"
            type="email"
            className="form-field__input"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            required
          />
        </div>
        <MembershipRoleFields roles={ENTITY_MEMBERSHIP_ROLES} selected={selectedRoles}
          onChange={(role) => setSelectedRoles((roles) => toggleRole(roles, role))} />
        <button type="submit" className="btn btn--primary" disabled={creating || action.selection !== null}>
          {creating ? t('common.loading') : t('entity.memberships.addAction')}
        </button>
      </form>

      <AdminActionSuccess message={action.success} />
      <ScrollableTable labelledBy="admin-heading">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">{t('entity.memberships.email')}</th>
              <th scope="col">{t('entity.memberships.status')}</th>
              <th scope="col">{t('entity.memberships.roles')}</th>
              <th scope="col">{t('common.actions')}</th>
            </tr>
          </thead>
          <tbody>
            {memberships.length === 0 ? (
              <tr>
                <td colSpan={4}>{t('entity.memberships.empty')}</td>
              </tr>
            ) : (
              memberships.map((membership) => {
                const selected = action.selection?.id === membership.id ? action.selection : null
                const editable = membership.status === 'Active'
                const editing = selected?.kind === 'roles'
                const revoking = selected?.kind === 'revoke'
                const orderedRoles = new Intl.ListFormat(i18n.language).format(
                  membership.roles.map((role) => t(`roles.${role}`, { defaultValue: role })),
                )
                return (
                  <Fragment key={membership.id}>
                    <tr>
                      <th scope="row" className="admin-row-label"><bdi>{membership.email}</bdi></th>
                      <td><StatusBadge status={membership.status} /></td>
                      <td>{orderedRoles || t('entity.memberships.noRoles')}</td>
                      <td>
                        {editable ? (
                          <div className="admin-row-actions">
                            <button type="button" className="btn btn--secondary" disabled={creating || action.selection !== null}
                              aria-expanded={editing} aria-controls={editing ? action.panelId : undefined}
                              onClick={(event) => {
                                setDraftRoles(membership.roles)
                                action.open({ id: membership.id, kind: 'roles' }, event.currentTarget)
                              }}>{t('entity.memberships.editRoles')}</button>
                            <button type="button" className="btn btn--secondary" disabled={creating || action.selection !== null}
                              aria-expanded={revoking} aria-controls={revoking ? action.panelId : undefined}
                              onClick={(event) => action.open({ id: membership.id, kind: 'revoke' }, event.currentTarget)}>
                              {t('entity.memberships.revokeAction')}
                            </button>
                          </div>
                        ) : null}
                      </td>
                    </tr>
                    {selected ? (
                      <tr className="admin-row-panel-row">
                        <td colSpan={4}>
                          <AdminRowAction id={action.panelId} title={t(editing ? 'entity.memberships.editRoles' : 'entity.memberships.revokeHeading')}
                            confirmLabel={t(editing ? 'adminActions.saveChanges' : 'entity.memberships.revokeAction')}
                            busy={action.phase === 'pending'} destructive={revoking}
                            disabled={editing && draftRoles.length === membership.roles.length && draftRoles.every((role) => membership.roles.includes(role))}
                            error={action.phase === 'failed' ? t(editing ? 'entity.memberships.rolesFailed' : 'entity.memberships.revokeFailed') : undefined}
                            onCancel={action.cancel}
                            onConfirm={() => editing
                              ? action.submit(() => saveRoles(membership.id), 'entity.memberships.rolesSaved')
                              : action.submit(() => revoke(membership.id), 'entity.memberships.revoked')}>
                            <dl className="admin-action-details">
                              <div><dt>{t('entity.memberships.email')}</dt><dd><bdi>{membership.email}</bdi></dd></div>
                            </dl>
                            {editing ? <MembershipRoleFields roles={[...new Set([...ENTITY_MEMBERSHIP_ROLES, ...membership.roles])]}
                              selected={draftRoles} disabled={action.phase === 'pending'}
                              onChange={(role) => setDraftRoles((roles) => toggleRole(roles, role))} />
                              : <p>{t('entity.memberships.revokeDescription')}</p>}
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

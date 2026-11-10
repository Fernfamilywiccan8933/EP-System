import { type FormEvent, useCallback, useEffect, useState } from 'react'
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
import { ForbiddenPanel } from '../components/ForbiddenPanel'
import { LoadingPanel } from '../components/LoadingPanel'

export function EntityMembershipsPage() {
  const { t } = useTranslation()
  const { capabilities } = useAuth()
  const entityId = capabilities?.activeGovernmentEntityId

  const [memberships, setMemberships] = useState<EntityMembershipResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [email, setEmail] = useState('')
  const [selectedRoles, setSelectedRoles] = useState<string[]>(['ProcurementOfficer'])
  const [creating, setCreating] = useState(false)

  const load = useCallback(async () => {
    if (!entityId) {
      return
    }
    setLoading(true)
    setError(null)
    try {
      const rows = await listEntityMemberships(entityId)
      setMemberships(rows)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('entity.memberships.loadFailed'))
    } finally {
      setLoading(false)
    }
  }, [entityId, t])

  useEffect(() => {
    void load()
  }, [load])

  if (!entityId) {
    return <ForbiddenPanel message={t('entity.memberships.requiresContext')} />
  }

  const toggleRole = (role: string) => {
    setSelectedRoles((current) =>
      current.includes(role)
        ? current.filter((item) => item !== role)
        : [...current, role],
    )
  }

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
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
      setError(err instanceof ApiError ? err.message : t('entity.memberships.createFailed'))
    } finally {
      setCreating(false)
    }
  }

  const handleRevoke = async (membershipId: string) => {
    setError(null)
    try {
      await revokeEntityMembership(entityId, membershipId)
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('entity.memberships.revokeFailed'))
    }
  }

  const handleRolesChange = async (membershipId: string, roles: string[]) => {
    setError(null)
    try {
      await replaceEntityMembershipRoles(entityId, membershipId, roles)
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('entity.memberships.rolesFailed'))
    }
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 className="page__title">{t('entity.memberships.title')}</h1>
      <p className="page__lead">{t('entity.memberships.description')}</p>

      {error ? (
        <p className="form-card__error" role="alert">
          {error}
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
        <fieldset className="role-picker">
          <legend>{t('entity.memberships.roles')}</legend>
          <div className="role-picker__options">
            {ENTITY_MEMBERSHIP_ROLES.map((role) => (
              <label key={role} className="role-picker__option">
                <input
                  type="checkbox"
                  checked={selectedRoles.includes(role)}
                  onChange={() => toggleRole(role)}
                />
                <span>{t(`roles.${role}`, { defaultValue: role })}</span>
              </label>
            ))}
          </div>
        </fieldset>
        <button type="submit" className="btn btn--primary" disabled={creating}>
          {creating ? t('common.loading') : t('entity.memberships.addAction')}
        </button>
      </form>

      <div className="data-table-wrap">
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
              memberships.map((membership) => (
                <tr key={membership.id}>
                  <td>{membership.email}</td>
                  <td>{membership.status}</td>
                  <td>
                    <select
                      className="form-field__input"
                      multiple
                      size={3}
                      value={membership.roles}
                      onChange={(e) => {
                        const roles = Array.from(e.target.selectedOptions).map(
                          (option) => option.value,
                        )
                        void handleRolesChange(membership.id, roles)
                      }}
                    >
                      {ENTITY_MEMBERSHIP_ROLES.map((role) => (
                        <option key={role} value={role}>
                          {t(`roles.${role}`, { defaultValue: role })}
                        </option>
                      ))}
                    </select>
                  </td>
                  <td>
                    <button
                      type="button"
                      className="btn btn--secondary"
                      onClick={() => void handleRevoke(membership.id)}
                    >
                      {t('entity.memberships.revokeAction')}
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

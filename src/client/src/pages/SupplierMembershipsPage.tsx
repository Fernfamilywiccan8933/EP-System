import { StatusBadge } from '../components/StatusBadge'
import { type FormEvent, useCallback, useEffect, useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SUPPLIER_MEMBERSHIP_ROLES } from '../api/permissions'
import { createSupplierMembership, listSupplierMemberships } from '../api/supplierApi'
import type { SupplierMembershipResponse } from '../api/types'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { ForbiddenPanel } from '../components/ForbiddenPanel'
import { LoadingPanel } from '../components/LoadingPanel'
import { ScrollableTable } from '../components/ScrollableTable'

export function SupplierMembershipsPage() {
  const { t, i18n } = useTranslation()
  const headingId = useId()
  const { capabilities } = useAuth()
  const supplierId = capabilities?.supplierOrganizationId

  const [memberships, setMemberships] = useState<SupplierMembershipResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [email, setEmail] = useState('')
  const [selectedRoles, setSelectedRoles] = useState<string[]>(['SupplierUser'])
  const [creating, setCreating] = useState(false)

  const load = useCallback(async () => {
    if (!supplierId) {
      return
    }
    setLoading(true)
    setError(null)
    try {
      const rows = await listSupplierMemberships(supplierId)
      setMemberships(rows)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('supplier.memberships.loadFailed'))
    } finally {
      setLoading(false)
    }
  }, [supplierId, t])

  useEffect(() => {
    void load()
  }, [load])

  if (!supplierId) {
    return <ForbiddenPanel message={t('supplier.memberships.requiresContext')} />
  }

  const toggleRole = (role: string) => {
    setSelectedRoles((current) =>
      current.includes(role) ? current.filter((item) => item !== role) : [...current, role],
    )
  }

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    setCreating(true)
    setError(null)
    try {
      await createSupplierMembership(supplierId, {
        email: email.trim(),
        roles: selectedRoles,
      })
      setEmail('')
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('supplier.memberships.createFailed'))
    } finally {
      setCreating(false)
    }
  }

  if (loading) {
    return <LoadingPanel />
  }

  const listFormat = new Intl.ListFormat(i18n.language)
  const roleLabel = (role: string) => t(`roles.${role}`, { defaultValue: role })

  return (
    <section className="page">
      <h1 id={headingId} className="page__title">{t('supplier.memberships.title')}</h1>
      {error ? (
        <p className="form-card__error" role="alert">
          {error}
        </p>
      ) : null}
      <form className="form-card form-card--inline" onSubmit={(event) => void handleCreate(event)}>
        <div className="form-field">
          <label className="form-field__label" htmlFor={`${headingId}-email`}>{t('supplier.memberships.email')}</label>
          <input id={`${headingId}-email`} type="email" dir="ltr" className="form-field__input"
            value={email} onChange={(event) => setEmail(event.target.value)} required />
        </div>
        <fieldset className="role-picker">
          <legend>{t('supplier.memberships.roles')}</legend>
          <div className="role-picker__options">
            {SUPPLIER_MEMBERSHIP_ROLES.map((role) => (
              <label key={role} className="role-picker__option">
                <input type="checkbox" checked={selectedRoles.includes(role)} onChange={() => toggleRole(role)} />
                {roleLabel(role)}
              </label>
            ))}
          </div>
        </fieldset>
        <button type="submit" className="btn btn--primary" disabled={creating}>
          {t('supplier.memberships.add')}
        </button>
      </form>
      <ScrollableTable labelledBy={headingId}>
        <table className="data-table data-table--scroll data-table--supplier">
          <thead>
            <tr>
              <th scope="col">{t('supplier.memberships.tableEmail')}</th>
              <th scope="col">{t('supplier.memberships.tableRoles')}</th>
              <th scope="col">{t('supplier.memberships.tableStatus')}</th>
            </tr>
          </thead>
          <tbody>
            {!error && !memberships.length && <tr><td colSpan={3}>{t('entity.memberships.empty')}</td></tr>}
            {memberships.map((membership) => (
              <tr key={membership.id}>
                <td className="data-table__wrap-text"><bdi dir="ltr">{membership.email}</bdi></td>
                <td>{listFormat.format(membership.roles.map(roleLabel))}</td>
                <td><StatusBadge status={membership.status} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </ScrollableTable>
    </section>
  )
}

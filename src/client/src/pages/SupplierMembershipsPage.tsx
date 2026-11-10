import { type FormEvent, useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SUPPLIER_MEMBERSHIP_ROLES } from '../api/permissions'
import { createSupplierMembership, listSupplierMemberships } from '../api/supplierApi'
import type { SupplierMembershipResponse } from '../api/types'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { ForbiddenPanel } from '../components/ForbiddenPanel'
import { LoadingPanel } from '../components/LoadingPanel'

export function SupplierMembershipsPage() {
  const { t } = useTranslation()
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

  return (
    <section>
      <h1>{t('supplier.memberships.title')}</h1>
      {error ? (
        <p className="form-error" role="alert">
          {error}
        </p>
      ) : null}
      <form className="stack" onSubmit={(event) => void handleCreate(event)}>
        <label>
          {t('supplier.memberships.email')}
          <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} required />
        </label>
        <fieldset>
          <legend>{t('supplier.memberships.roles')}</legend>
          {SUPPLIER_MEMBERSHIP_ROLES.map((role) => (
            <label key={role}>
              <input
                type="checkbox"
                checked={selectedRoles.includes(role)}
                onChange={() => toggleRole(role)}
              />
              {role}
            </label>
          ))}
        </fieldset>
        <button type="submit" disabled={creating}>
          {t('supplier.memberships.add')}
        </button>
      </form>
      <table className="data-table">
        <thead>
          <tr>
            <th>{t('supplier.memberships.tableEmail')}</th>
            <th>{t('supplier.memberships.tableRoles')}</th>
            <th>{t('supplier.memberships.tableStatus')}</th>
          </tr>
        </thead>
        <tbody>
          {memberships.map((membership) => (
            <tr key={membership.id}>
              <td>{membership.email}</td>
              <td>{membership.roles.join(', ')}</td>
              <td>{membership.status}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

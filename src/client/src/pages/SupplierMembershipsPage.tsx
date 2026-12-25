import { StatusBadge } from '../components/StatusBadge'
import { type FormEvent, useCallback, useEffect, useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SUPPLIER_REPRESENTATIVE } from '../api/permissions'
import { createSupplierMembership, inviteSupplierRepresentative, listSupplierMemberships, revokeSupplierMembership } from '../api/supplierApi'
import { invitationSignupLink } from '../api/enrollmentApi'
import type { SupplierMembershipResponse } from '../api/types'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { ForbiddenPanel } from '../components/ForbiddenPanel'
import { LoadingPanel } from '../components/LoadingPanel'
import { ScrollableTable } from '../components/ScrollableTable'

export function SupplierMembershipsPage() {
  const { t } = useTranslation()
  const headingId = useId()
  const { capabilities } = useAuth()
  const supplierId = capabilities?.supplierOrganizationId

  const [memberships, setMemberships] = useState<SupplierMembershipResponse[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [email, setEmail] = useState('')
  const [creating, setCreating] = useState(false)
  const [inviteEmail, setInviteEmail] = useState('')
  const [invitation, setInvitation] = useState('')
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState('')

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

  const handleCreate = async (event: FormEvent) => {
    event.preventDefault()
    setCreating(true)
    setError(null)
    try {
      await createSupplierMembership(supplierId, {
        email: email.trim(),
      })
      setEmail('')
      await load()
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('supplier.memberships.createFailed'))
    } finally {
      setCreating(false)
    }
  }

  async function issueInvitation(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || !supplierId) return
    setBusy(true)
    setError(null)
    setNotice('')
    setInvitation('')
    try {
      const { token } = await inviteSupplierRepresentative(supplierId, inviteEmail.trim())
      setInvitation(invitationSignupLink(token))
      setInviteEmail('')
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('enrollment.failed'))
    } finally {
      setBusy(false)
    }
  }

  async function revoke(membership: SupplierMembershipResponse) {
    if (busy || !supplierId || !window.confirm(t('supplier.memberships.confirmRevoke', { email: membership.email }))) return
    setBusy(true)
    setError(null)
    setNotice('')
    try {
      await revokeSupplierMembership(supplierId, membership.id)
      setMemberships(rows => rows.map(row => row.id === membership.id ? { ...row, status: 'Revoked' } : row))
      setNotice(t('supplier.memberships.revoked'))
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('supplier.memberships.revokeFailed'))
    } finally {
      setBusy(false)
    }
  }

  if (loading) {
    return <LoadingPanel />
  }

  return (
    <section className="page">
      <h1 id={headingId} className="page__title">{t('supplier.memberships.title')}</h1>
      {error ? (
        <p className="form-card__error" role="alert">
          {error}
        </p>
      ) : null}
      {notice && <p role="status">{notice}</p>}
      <form className="form-card" onSubmit={event => void issueInvitation(event)}>
        <h2>{t('enrollment.invite')}</h2>
        <div className="form-field">
          <label htmlFor={`${headingId}-invite-email`}>{t('auth.email')}</label>
          <input id={`${headingId}-invite-email`} className="form-field__input" type="email" dir="ltr" value={inviteEmail}
            required maxLength={254} onChange={event => setInviteEmail(event.currentTarget.value)} />
        </div>
        <button type="submit" className="btn btn--primary" disabled={busy}>{t('enrollment.createLink')}</button>
        {invitation && <div className="form-field">
          <label htmlFor={`${headingId}-invite-link`}>{t('enrollment.link')}</label>
          <input id={`${headingId}-invite-link`} className="form-field__input" dir="ltr" readOnly value={invitation}
            onFocus={event => event.currentTarget.select()} />
          <p>{t('enrollment.share')}</p>
        </div>}
      </form>
      <form className="form-card form-card--inline" onSubmit={(event) => void handleCreate(event)}>
        <div className="form-field">
          <label className="form-field__label" htmlFor={`${headingId}-email`}>{t('supplier.memberships.email')}</label>
          <input id={`${headingId}-email`} type="email" dir="ltr" className="form-field__input"
            value={email} onChange={(event) => setEmail(event.target.value)} required />
        </div>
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
              <th scope="col">{t('supplier.memberships.tableActions')}</th>
            </tr>
          </thead>
          <tbody>
            {!error && !memberships.length && <tr><td colSpan={4}>{t('entity.memberships.empty')}</td></tr>}
            {memberships.map((membership) => (
              <tr key={membership.id}>
                <td className="data-table__wrap-text"><bdi dir="ltr">{membership.email}</bdi></td>
                <td>
                  {t(`roles.${SUPPLIER_REPRESENTATIVE}`)}
                  {membership.canManageUsers && <div>{t('enrollment.manageSupplierUsers')}</div>}
                </td>
                <td><StatusBadge status={membership.status} /></td>
                <td>{membership.status === 'Active' && !membership.canManageUsers &&
                  <button type="button" className="btn btn--secondary" disabled={busy} onClick={() => void revoke(membership)}>
                    {t('supplier.memberships.revoke')}
                  </button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </ScrollableTable>
    </section>
  )
}

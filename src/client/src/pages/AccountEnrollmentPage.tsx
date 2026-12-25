import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { createSupplierOrganization, getEnrollmentOptions, invitationSignupLink, inviteAccount, setSupplierUserManagement, type EnrollmentKind } from '../api/enrollmentApi'
import { ApiError } from '../api/httpClient'
import { ENTITY_MEMBERSHIP_ROLES, SUPPLIER_REPRESENTATIVE } from '../api/permissions'
import { useApiRequest } from '../api/useApiRequest'
import { LoadingPanel } from '../components/LoadingPanel'

export function AccountEnrollmentPage() {
  const { t, i18n } = useTranslation()
  const { state, updateData, retry } = useApiRequest(getEnrollmentOptions)
  const [kind, setKind] = useState<EnrollmentKind>('entity')
  const [organization, setOrganization] = useState('')
  const [role, setRole] = useState('')
  const [link, setLink] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const options = state.status === 'loaded' ? state.data : null
  const organizations = kind === 'entity' ? options?.entities : options?.suppliers

  async function invite(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const fields = new FormData(event.currentTarget)
    const email = String(fields.get('email')).trim()
    setBusy(true)
    setError('')
    setLink('')
    setNotice('')
    try {
      const result = await inviteAccount({
        email, kind, organizationId: organization,
        role: kind === 'supplier' ? SUPPLIER_REPRESENTATIVE : role || undefined,
        canManageSupplierUsers: kind === 'supplier' && fields.has('manageSupplierUsers'),
      })
      setLink(invitationSignupLink(result.token))
    } catch (failure) {
      setError(failure instanceof ApiError && failure.message ? failure.message : t('enrollment.failed'))
    } finally {
      setBusy(false)
    }
  }

  async function addSupplier(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const form = event.currentTarget
    const data = new FormData(form)
    setBusy(true)
    setError('')
    setNotice('')
    try {
      const supplier = await createSupplierOrganization({
        code: String(data.get('code')).trim(),
        nameEn: String(data.get('nameEn')).trim(),
        nameAr: String(data.get('nameAr')).trim(),
      })
      updateData(previous => ({ ...previous, suppliers: [...previous.suppliers, supplier] }))
      setOrganization(supplier.id)
      setNotice(t('enrollment.supplierAdded'))
      form.reset()
    } catch (failure) {
      setError(failure instanceof ApiError && failure.message ? failure.message : t('enrollment.failed'))
    } finally {
      setBusy(false)
    }
  }

  async function updateSupplierDelegation(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const fields = new FormData(event.currentTarget)
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await setSupplierUserManagement(String(fields.get('supplier')), String(fields.get('email')).trim(), fields.get('enabled') === 'yes')
      setNotice(t('enrollment.supplierDelegationSaved'))
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status !== 404 ? failure.message : t('enrollment.supplierDelegationFailed'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="page">
      <h1>{t('enrollment.title')}</h1>
      <p className="page__lead">{t('enrollment.intro')}</p>
      {state.status === 'loading' && <LoadingPanel />}
      {state.status === 'failed' && <div className="panel">
        <p role="alert">{t('enrollment.loadFailed')}</p>
        <button className="btn btn--outline" type="button" onClick={retry}>{t('common.retry')}</button>
      </div>}
      {options && <>
        <form className="form-card" onSubmit={invite}>
          <h2>{t('enrollment.invite')}</h2>
          <fieldset className="enrollment-fields" disabled={busy}>
            <div className="form-field">
              <label htmlFor="invite-kind">{t('enrollment.kind')}</label>
              <select className="form-field__input" id="invite-kind" value={kind} onChange={event => {
                setKind(event.currentTarget.value === 'supplier' ? 'supplier' : 'entity')
                setOrganization('')
                setRole('')
                setLink('')
                setNotice('')
                setError('')
              }}>
                <option value="entity">{t('enrollment.entity')}</option>
                <option value="supplier">{t('enrollment.supplier')}</option>
              </select>
            </div>
            <div className="form-field">
              <label htmlFor="invite-org">{t('enrollment.organization')}</label>
              <select className="form-field__input" id="invite-org" value={organization}
                required onChange={event => setOrganization(event.currentTarget.value)}>
                <option value="">{t('enrollment.select')}</option>
                {organizations?.map(item => (
                  <option key={item.id} value={item.id}>{item.code} â€” {i18n.dir() === 'rtl' ? item.nameAr || item.nameEn : item.nameEn}</option>
                ))}
              </select>
            </div>
            {kind === 'entity' ? <div className="form-field">
              <label htmlFor="invite-role">{t('enrollment.role')}</label>
              <select className="form-field__input" id="invite-role" value={role}
                onChange={event => setRole(event.currentTarget.value)}>
                <option value="">{t('enrollment.noEntityRole')}</option>
                {ENTITY_MEMBERSHIP_ROLES.map(value => <option key={value} value={value}>{t(`roles.${value}`)}</option>)}
              </select>
            </div> : <div className="form-field">
              <span>{t(`roles.${SUPPLIER_REPRESENTATIVE}`)}</span>
              <label className="role-picker__option">
                <input type="checkbox" name="manageSupplierUsers" />
                {t('enrollment.manageSupplierUsers')}
              </label>
            </div>}
            <div className="form-field">
              <label htmlFor="invite-email">{t('auth.email')}</label>
              <input className="form-field__input" id="invite-email" name="email" type="email" dir="ltr" required maxLength={254} />
            </div>
          </fieldset>
          <button className="btn btn--primary" type="submit" disabled={busy}>{t('enrollment.createLink')}</button>
          {link && <div className="form-field">
            <label htmlFor="invitation-link">{t('enrollment.link')}</label>
            <input className="form-field__input" id="invitation-link" dir="ltr" value={link} readOnly onFocus={event => event.currentTarget.select()} />
            <p>{t('enrollment.share')}</p>
            <button className="btn btn--outline" type="button" onClick={async () => {
              try {
                await navigator.clipboard.writeText(link)
                setNotice(t('enrollment.copied'))
              } catch {
                setNotice(t('enrollment.copyManually'))
              }
            }}>{t('enrollment.copy')}</button>
          </div>}
        </form>
        {kind === 'supplier' && <form className="form-card" onSubmit={updateSupplierDelegation}>
          <h2>{t('enrollment.supplierDelegation')}</h2>
          <fieldset className="enrollment-fields" disabled={busy}>
            <div className="form-field">
              <label htmlFor="delegation-supplier">{t('enrollment.organization')}</label>
              <select id="delegation-supplier" className="form-field__input" name="supplier" required>
                <option value="">{t('enrollment.select')}</option>
                {options.suppliers.map(item => (
                  <option key={item.id} value={item.id}>{item.code} — {i18n.dir() === 'rtl' ? item.nameAr || item.nameEn : item.nameEn}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label htmlFor="delegation-email">{t('auth.email')}</label>
              <input id="delegation-email" className="form-field__input" name="email" dir="ltr" type="email" maxLength={254} required />
            </div>
            <div className="form-field">
              <label htmlFor="delegation-permission">{t('enrollment.manageSupplierUsers')}</label>
              <select id="delegation-permission" className="form-field__input" name="enabled" required defaultValue="">
                <option value="">{t('enrollment.select')}</option>
                <option value="yes">{t('enrollment.grantPermission')}</option>
                <option value="no">{t('enrollment.revokePermission')}</option>
              </select>
            </div>
          </fieldset>
          <button className="btn btn--primary" disabled={busy}>{t('enrollment.savePermission')}</button>
        </form>}
        {kind === 'supplier' && <form className="form-card" onSubmit={addSupplier}>
          <h2>{t('enrollment.addSupplier')}</h2>
          <fieldset className="enrollment-fields" disabled={busy}>
            <div className="form-field">
              <label htmlFor="supplier-code">{t('enrollment.code')}</label>
              <input className="form-field__input" id="supplier-code" name="code" dir="ltr" required maxLength={64} />
            </div>
            <div className="form-field">
              <label htmlFor="supplier-name-en">{t('enrollment.nameEn')}</label>
              <input className="form-field__input" id="supplier-name-en" name="nameEn" dir="ltr" required maxLength={256} />
            </div>
            <div className="form-field">
              <label htmlFor="supplier-name-ar">{t('enrollment.nameAr')}</label>
              <input className="form-field__input" id="supplier-name-ar" name="nameAr" dir="rtl" maxLength={256} />
            </div>
          </fieldset>
          <button className="btn btn--primary" disabled={busy}>{t('enrollment.addSupplier')}</button>
        </form>}
      </>}
      {error && <p className="form-card__error" role="alert">{error}</p>}
      {notice && <p role="status">{notice}</p>}
    </section>
  )
}

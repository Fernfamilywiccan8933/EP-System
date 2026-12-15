import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { createSupplierOrganization, getEnrollmentOptions, inviteAccount, type EnrollmentKind } from '../api/enrollmentApi'
import { ApiError } from '../api/httpClient'
import { ENTITY_MEMBERSHIP_ROLES, SUPPLIER_MEMBERSHIP_ROLES } from '../api/permissions'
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
  const roles = kind === 'entity' ? ENTITY_MEMBERSHIP_ROLES : SUPPLIER_MEMBERSHIP_ROLES

  async function invite(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const email = String(new FormData(event.currentTarget).get('email')).trim()
    setBusy(true)
    setError('')
    setLink('')
    setNotice('')
    try {
      const result = await inviteAccount({ email, kind, organizationId: organization, role })
      const url = new URL('/signup', window.location.origin)
      url.hash = new URLSearchParams({ invite: result.token }).toString()
      setLink(url.toString())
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
                  <option key={item.id} value={item.id}>{item.code} — {i18n.dir() === 'rtl' ? item.nameAr || item.nameEn : item.nameEn}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label htmlFor="invite-role">{t('enrollment.role')}</label>
              <select className="form-field__input" id="invite-role" value={role}
                required onChange={event => setRole(event.currentTarget.value)}>
                <option value="">{t('enrollment.select')}</option>
                {roles.map(value => <option key={value} value={value}>{t(`roles.${value}`)}</option>)}
              </select>
            </div>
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

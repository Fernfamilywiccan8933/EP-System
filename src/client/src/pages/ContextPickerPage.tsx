import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router-dom'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'

export function ContextPickerPage() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const {
    entityMemberships,
    supplierMemberships,
    switchEntity,
    switchSupplier,
    user,
  } = useAuth()
  const [error, setError] = useState<string | null>(null)
  const [busyId, setBusyId] = useState<string | null>(null)

  const entityLabel = (nameEn: string, nameAr: string) =>
    i18n.language === 'ar' ? nameAr || nameEn : nameEn || nameAr

  const handleEntity = async (governmentEntityId: string) => {
    setError(null)
    setBusyId(governmentEntityId)
    try {
      await switchEntity(governmentEntityId)
      navigate('/', { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('context.switchFailed'))
    } finally {
      setBusyId(null)
    }
  }

  const handleSupplier = async (supplierId: string) => {
    setError(null)
    setBusyId(supplierId)
    try {
      await switchSupplier(supplierId)
      navigate('/', { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('context.switchFailed'))
    } finally {
      setBusyId(null)
    }
  }

  return (
    <section className="page">
      <h1 className="page__title">{t('context.title')}</h1>
      <p className="page__lead">{t('context.description')}</p>

      {user?.activeGovernmentEntityId || user?.supplierOrganizationId ? (
        <p className="page__meta">{t('context.alreadyActive')}</p>
      ) : null}

      {error ? (
        <p className="form-card__error" role="alert">
          {error}
        </p>
      ) : null}

      {entityMemberships.length > 0 ? (
        <div className="picker-section">
          <h2 className="picker-section__title">{t('context.entitiesHeading')}</h2>
          <ul className="picker-list">
            {entityMemberships.map((membership) => (
              <li key={membership.membershipId} className="picker-list__item">
                <div>
                  <p className="picker-list__primary">
                    {entityLabel(membership.nameEn, membership.nameAr)}
                  </p>
                  <p className="picker-list__secondary">
                    {membership.entityCode} · {membership.status}
                  </p>
                </div>
                <button
                  type="button"
                  className="btn btn--primary"
                  disabled={busyId !== null}
                  onClick={() => void handleEntity(membership.governmentEntityId)}
                >
                  {busyId === membership.governmentEntityId
                    ? t('common.loading')
                    : t('context.selectEntity')}
                </button>
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {supplierMemberships.length > 0 ? (
        <div className="picker-section">
          <h2 className="picker-section__title">{t('context.suppliersHeading')}</h2>
          <ul className="picker-list">
            {supplierMemberships.map((membership) => (
              <li key={membership.membershipId} className="picker-list__item">
                <div>
                  <p className="picker-list__primary">
                    {entityLabel(membership.legalName, membership.legalNameAr ?? '')}
                  </p>
                  <p className="picker-list__secondary">
                    {membership.supplierCode} · {membership.status}
                  </p>
                </div>
                <button
                  type="button"
                  className="btn btn--primary"
                  disabled={busyId !== null}
                  onClick={() => void handleSupplier(membership.supplierId)}
                >
                  {busyId === membership.supplierId
                    ? t('common.loading')
                    : t('context.selectSupplier')}
                </button>
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {entityMemberships.length === 0 && supplierMemberships.length === 0 ? (
        <p className="page__meta">{t('context.noMemberships')}</p>
      ) : null}
    </section>
  )
}

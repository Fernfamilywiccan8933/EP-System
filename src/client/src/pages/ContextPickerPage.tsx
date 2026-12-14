import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { entityOption, supplierOption, useActiveOrganization, type OrganizationOption } from '../auth/organizations'
import { isOrganizationPicker, returnDestination } from '../routes/returnDestination'

export function ContextPickerPage() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const { search } = useLocation()
  const destination = returnDestination(search)
  const resume = destination && !isOrganizationPicker(destination.pathname) ? destination : undefined
  const { entityMemberships, supplierMemberships, switchEntity, switchSupplier } = useAuth()
  const active = useActiveOrganization(i18n.language)
  const [error, setError] = useState<string | null>(null)
  const [pending, setPending] = useState<OrganizationOption | null>(null)
  const groups = [
    {
      heading: 'context.entitiesHeading',
      options: entityMemberships.map((membership) => entityOption(membership, i18n.language)),
    },
    {
      heading: 'context.suppliersHeading',
      options: supplierMemberships.map((membership) => supplierOption(membership, i18n.language)),
    },
  ].filter((group) => group.options.length > 0)

  const selectOrganization = async (option: OrganizationOption) => {
    if (pending) return
    setError(null)
    setPending(option)
    try {
      const switchContext = option.kind === 'entity' ? switchEntity : switchSupplier
      await switchContext(option.id)
      void navigate(resume ?? '/', { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('context.switchFailed'))
    } finally {
      setPending(null)
    }
  }

  return (
    <section className="page">
      <h1 className="page__title">{t('context.chooseOrganization')}</h1>
      <p className="page__lead">{t('context.description')}</p>
      {resume && <p className="page__meta">{t('context.resumeDestination')}</p>}

      {error && <p className="form-card__error" role="alert">{error}</p>}
      <p className="page__meta picker-progress" role="status">
        {pending ? t('context.switching', { name: pending.name }) : ''}
      </p>

      {groups.map((group) => (
        <section className="picker-section" key={group.heading}>
          <h2 className="picker-section__title">{t(group.heading)}</h2>
          <ul className="picker-list" role="list">
            {group.options.map((option) => {
              const current = active?.kind === option.kind && active.id === option.id
              const action = t(option.kind === 'entity' ? 'context.selectEntity' : 'context.selectSupplier')
              return (
                <li
                  key={option.membershipId}
                  className={current ? 'picker-list__item picker-list__item--current' : 'picker-list__item'}
                  aria-current={current ? 'true' : undefined}
                >
                  <div className="picker-list__details">
                    <p className="picker-list__primary"><bdi>{option.name}</bdi></p>
                    <p className="picker-list__secondary">
                      <bdi>{option.code}</bdi> · {t(`adminActions.status.${option.status}`, { defaultValue: option.status })}
                    </p>
                  </div>
                  {current ? (
                    <span className="picker-list__current">{t('context.currentOrganization')}</span>
                  ) : (
                    <button
                      type="button"
                      className="btn btn--secondary"
                      aria-label={t('context.selectOrganizationNamed', { action, name: option.name })}
                      disabled={pending !== null}
                      onClick={() => void selectOrganization(option)}
                    >
                      {action}
                    </button>
                  )}
                </li>
              )
            })}
          </ul>
        </section>
      ))}

      {groups.length === 0 && <p className="page__meta">{t('context.noMemberships')}</p>}
      {resume && <Link to="/">{t('auth.continueHome')}</Link>}
    </section>
  )
}

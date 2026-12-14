import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { destinationLink } from '../routes/returnDestination'

type ForbiddenPanelProps = {
  message?: string
  unavailable?: boolean
}

export function ForbiddenPanel({ message, unavailable = false }: ForbiddenPanelProps) {
  const { t } = useTranslation()
  const location = useLocation()
  const { entityMemberships, supplierMemberships } = useAuth()
  const canChooseOrganization = !unavailable && entityMemberships.length + supplierMemberships.length > 0
  return (
    <section className="state-panel state-panel--forbidden">
      <h1 className="state-panel__title">{t(unavailable ? 'common.unavailableTitle' : 'common.forbiddenTitle')}</h1>
      <p className="state-panel__body" role="alert">
        {message ?? t(unavailable ? 'common.unavailableBody' : 'common.forbiddenBody')}
      </p>
      <div className="state-panel__actions">
        <Link to="/">{t('auth.continueHome')}</Link>
        {canChooseOrganization && (
          <Link to={destinationLink('/context', location)}>{t('context.chooseOrganization')}</Link>
        )}
      </div>
    </section>
  )
}

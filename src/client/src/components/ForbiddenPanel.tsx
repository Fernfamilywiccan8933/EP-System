import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'

type ForbiddenPanelProps = {
  message?: string
  unavailable?: boolean
}

export function ForbiddenPanel({ message, unavailable = false }: ForbiddenPanelProps) {
  const { t } = useTranslation()
  return (
    <section className="state-panel state-panel--forbidden">
      <h1 className="state-panel__title">{t(unavailable ? 'common.unavailableTitle' : 'common.forbiddenTitle')}</h1>
      <p className="state-panel__body" role="alert">
        {message ?? t(unavailable ? 'common.unavailableBody' : 'common.forbiddenBody')}
      </p>
      <div className="state-panel__actions">
        <Link to="/">{t('auth.continueHome')}</Link>
      </div>
    </section>
  )
}

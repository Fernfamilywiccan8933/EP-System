import { useTranslation } from 'react-i18next'

type ForbiddenPanelProps = {
  message?: string
}

export function ForbiddenPanel({ message }: ForbiddenPanelProps) {
  const { t } = useTranslation()
  return (
    <div className="state-panel state-panel--forbidden" role="alert">
      <p className="state-panel__title">{t('common.forbiddenTitle')}</p>
      <p className="state-panel__body">{message ?? t('common.forbiddenBody')}</p>
    </div>
  )
}

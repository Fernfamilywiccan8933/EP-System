import { useTranslation } from 'react-i18next'

export function LoadingPanel() {
  const { t } = useTranslation()
  return (
    <div className="state-panel" role="status" aria-live="polite">
      <p className="state-panel__title">{t('common.loading')}</p>
    </div>
  )
}

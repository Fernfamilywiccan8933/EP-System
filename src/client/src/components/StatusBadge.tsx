import { useTranslation } from 'react-i18next'

export function StatusBadge({ status, label }: { status: string; label?: string }) {
  const { t } = useTranslation()
  return <span className={`status status--${status.toLowerCase()}`}>
    {label ?? t(`adminActions.status.${status}`, { defaultValue: status })}
  </span>
}

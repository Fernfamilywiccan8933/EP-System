import { useTranslation } from 'react-i18next'

export function RecordDetails({ recordId, eventCode }: { recordId?: string | null; eventCode?: string }) {
  const { t } = useTranslation()
  if (!recordId && !eventCode) return null

  return <details className="record-details">
    <summary>{t('common.viewDetails')}</summary>
    <dl>
      {recordId && <div><dt>{t('common.recordId')}</dt><dd><bdi dir="ltr">{recordId}</bdi></dd></div>}
      {eventCode && <div><dt>{t('platform.audit.eventCode')}</dt><dd><bdi dir="ltr">{eventCode}</bdi></dd></div>}
    </dl>
  </details>
}

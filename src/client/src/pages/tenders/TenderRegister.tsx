import '../../styles/register.css'
import { ChevronRight } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import type { EntityTenderListItem, SupplierTenderListItem } from '../../api/tenderApi'
import { ScrollableTable } from '../../components/ScrollableTable'
import { SupplierTenderStatus, TenderDate, TenderStatusBadge } from './TenderElements'
import { direction, languageFor, translated } from './tenderPresentation'

export type RegisterItem = EntityTenderListItem | SupplierTenderListItem

export function TenderRegister({
  items,
  basePath,
  search = '',
  issuer,
  now,
  labelledBy,
}: {
  items: RegisterItem[]
  basePath: string
  search?: string
  issuer?: string
  now: number
  labelledBy: string
}) {
  const { t, i18n } = useTranslation()
  const locale = languageFor(i18n.language)
  return (
    <ScrollableTable labelledBy={labelledBy}>
      <table className="data-table register">
        <thead>
          <tr>
            <th scope="col">{t('command.tender')}</th>
            <th scope="col">{t('command.issuer')}</th>
            <th scope="col">{t('command.deadline')}</th>
            <th scope="col">{t('command.status')}</th>
          </tr>
        </thead>
        <tbody>
          {items.map((item) => {
            const title = translated(item.titles, locale)
            return (
              <tr key={item.id}>
                <th scope="row">
                  <div className="subject">
                    {'status' in item && (
                      <bdi className="reference" dir="ltr" title={item.id}>
                        {item.id.slice(0, 12)}
                      </bdi>
                    )}
                    <Link
                      to={{ pathname: basePath + '/' + item.id, search }}
                      data-tender-id={item.id}
                      lang={title?.language}
                      dir={title ? direction(title.language) : undefined}
                    >
                      {title?.title ?? t('tenders.untitled')}
                    </Link>
                  </div>
                </th>
                <td>
                  <bdi>
                    {'entityNameEn' in item ? (locale === 'ar' ? item.entityNameAr : item.entityNameEn) : issuer}
                  </bdi>
                </td>
                <td>
                  <TenderDate value={item.submissionDeadlineUtc} exact={'entityNameEn' in item} />
                </td>
                <td>
                  <div className="row-status">
                    {'status' in item ? (
                      <TenderStatusBadge status={item.status} />
                    ) : (
                      <SupplierTenderStatus deadline={item.submissionDeadlineUtc} now={now} />
                    )}
                    <ChevronRight className="forward" size={16} aria-hidden />
                  </div>
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </ScrollableTable>
  )
}

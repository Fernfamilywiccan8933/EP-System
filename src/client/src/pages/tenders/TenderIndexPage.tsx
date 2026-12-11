import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { Permissions } from '../../api/permissions'
import { listEntityTenders, listSupplierTenders, type EntityTenderListItem, type SupplierTenderListItem, type TenderPage } from '../../api/tenderApi'
import { useAuth } from '../../auth/AuthContext'
import { ForbiddenPanel } from '../../components/ForbiddenPanel'
import { LoadingPanel } from '../../components/LoadingPanel'
import { TenderDate, TenderError, TenderStatusBadge } from './TenderElements'
import { direction, languageFor, translated } from './tenderPresentation'
import { useTenderRequest } from './useTenderRequest'

export function TenderIndexPage({ supplier = false }: { supplier?: boolean }) {
  const { capabilities } = useAuth()
  const contextId = supplier ? capabilities?.supplierOrganizationId : capabilities?.activeGovernmentEntityId
  if (!contextId) return <ForbiddenPanel />
  return <TenderIndex key={contextId} contextId={contextId} supplier={supplier} />
}

function TenderIndex({ contextId, supplier }: { contextId: string; supplier: boolean }) {
  const { t } = useTranslation()
  const { hasPermission } = useAuth()
  const [page, setPage] = useState(1)
  const basePath = supplier ? '/supplier/tenders' : '/entity/tenders'

  return (
    <section className="page tender-page">
      <header className="tender-heading">
        <h1 className="page__title">{t(supplier ? 'tenders.supplierHeading' : 'tenders.entityHeading')}</h1>
        {!supplier && hasPermission(Permissions.entityTendersCreate) ? (
          <Link className="btn btn--primary tender-button-link" to={`${basePath}/new`}>{t('tenders.create')}</Link>
        ) : null}
      </header>
      <TenderList key={page} contextId={contextId} supplier={supplier} basePath={basePath} page={page} changePage={setPage} />
    </section>
  )
}

type ListItem = EntityTenderListItem | SupplierTenderListItem

function TenderList({ contextId, supplier, basePath, page, changePage }: {
  contextId: string; supplier: boolean; basePath: string; page: number; changePage: (page: number) => void
}) {
  const { t, i18n } = useTranslation()
  const locale = languageFor(i18n.language)
  const load = useCallback((signal: AbortSignal): Promise<TenderPage<ListItem>> => supplier
    ? listSupplierTenders(contextId, page, signal)
    : listEntityTenders(contextId, page, signal), [contextId, page, supplier])
  const { state, retry } = useTenderRequest(load)
  if (state.status === 'loading') return <LoadingPanel />
  if (state.status === 'failed') return <TenderError error={state.error} retry={retry} />

  return (
    <>
      {state.data.items.length ? (
        <ul className="tender-list">
          {state.data.items.map((item) => {
            const title = translated(item.titles, locale)
            return (
              <li className="tender-list__item" key={item.id}>
                <div>
                  <h2><Link to={`${basePath}/${item.id}`} lang={title?.language} dir={title ? direction(title.language) : undefined}>
                    {title?.title ?? t('tenders.untitled')}
                  </Link></h2>
                  {'entityNameEn' in item ? <p>{locale === 'ar' ? item.entityNameAr : item.entityNameEn}</p> : null}
                </div>
                <div className="tender-list__meta">
                  <span>{t('tenders.deadline')} <TenderDate value={item.submissionDeadlineUtc} /></span>
                  {'status' in item ? <TenderStatusBadge status={item.status} /> : null}
                </div>
              </li>
            )
          })}
        </ul>
      ) : (
        <div className="state-panel"><p className="state-panel__title">{t(supplier ? 'tenders.emptySupplier' : 'tenders.emptyEntity')}</p></div>
      )}
      {page > 1 || state.data.hasNextPage ? (
        <nav aria-label={t('tenders.pagination')} className="tender-actions tender-pagination">
          <button className="btn btn--secondary" type="button" disabled={page === 1} onClick={() => changePage(page - 1)}>{t('tenders.previous')}</button>
          <span>{t('tenders.pageNumber', { page: new Intl.NumberFormat(locale).format(page) })}</span>
          <button className="btn btn--secondary" type="button" disabled={!state.data.hasNextPage} onClick={() => changePage(page + 1)}>{t('tenders.next')}</button>
        </nav>
      ) : null}
    </>
  )
}

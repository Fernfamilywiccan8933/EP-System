import { useCallback } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useSearchParams } from 'react-router-dom'
import { Permissions } from '../../api/permissions'
import {
  listEntityTenders, listSupplierTenders, listTenderIssuers,
  type EntityTenderListItem, type SupplierTenderListItem, type TenderPage,
} from '../../api/tenderApi'
import { useApiRequest } from '../../api/useApiRequest'
import { useAuth } from '../../auth/AuthContext'
import { ForbiddenPanel } from '../../components/ForbiddenPanel'
import { LoadingPanel } from '../../components/LoadingPanel'
import { Pagination } from '../../components/Pagination'
import { SupplierTenderStatus, TenderDate, TenderError, TenderStatusBadge } from './TenderElements'
import { direction, languageFor, translated } from './tenderPresentation'
import { useTenderClock } from './useTenderClock'

const entityIdPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

function closingDay(value: string | null) {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return undefined
  const calendarDay = new Date(`${value}T00:00:00Z`)
  if (!Number.isFinite(calendarDay.getTime()) || calendarDay.toISOString().slice(0, 10) !== value) return undefined

  // Compute each local midnight separately because a calendar day can span 23 or 25 hours.
  calendarDay.setUTCDate(calendarDay.getUTCDate() + 1)
  const nextDay = calendarDay.toISOString().slice(0, 10)
  const from = new Date(`${value}T00:00:00`)
  const before = new Date(`${nextDay}T00:00:00`)
  if (!Number.isFinite(before.getTime()) || from.getUTCFullYear() < 1 || before.getUTCFullYear() > 9999) return undefined
  return { date: value, from: from.toISOString(), before: before.toISOString() }
}

export function TenderIndexPage({ supplier = false }: { supplier?: boolean }) {
  const { capabilities } = useAuth()
  const contextId = supplier ? capabilities?.supplierOrganizationId : capabilities?.activeGovernmentEntityId
  if (!contextId) return <ForbiddenPanel />
  return <TenderIndex key={contextId} contextId={contextId} supplier={supplier} />
}

type ListItem = EntityTenderListItem | SupplierTenderListItem
type FilterKey = 'status' | 'issuingEntityId' | 'closingDate' | 'availability' | 'sort'

function TenderIndex({ contextId, supplier }: { contextId: string; supplier: boolean }) {
  const { t, i18n } = useTranslation()
  const locale = languageFor(i18n.language)
  const { hasPermission } = useAuth()
  const { search } = useLocation()
  const [query, setQuery] = useSearchParams()
  const basePath = supplier ? '/supplier/tenders' : '/entity/tenders'
  const requestedPage = Number(query.get('page'))
  const page = Number.isInteger(requestedPage) && requestedPage > 0 && requestedPage <= 2_147_483_647 ? requestedPage : 1
  const requestedStatus = query.get('status')
  const status = !supplier && (requestedStatus === 'Draft' || requestedStatus === 'Published') ? requestedStatus : undefined
  const requestedIssuer = query.get('issuingEntityId')
  const issuingEntityId = supplier && requestedIssuer && entityIdPattern.test(requestedIssuer)
    ? requestedIssuer.toLowerCase()
    : undefined
  const closing = supplier ? closingDay(query.get('closingDate')) : undefined
  const closingFromUtc = closing?.from
  const closingBeforeUtc = closing?.before
  const requestedAvailability = query.get('availability')
  const availability = supplier && (requestedAvailability === 'Open' || requestedAvailability === 'Closed')
    ? requestedAvailability
    : undefined
  const sort = supplier && query.get('sort') === 'ClosingSoonest' ? 'ClosingSoonest' : undefined
  const hasFilters = Boolean(status || issuingEntityId || closing || availability || sort)
  const now = useTenderClock(supplier)

  const load = useCallback((signal: AbortSignal): Promise<TenderPage<ListItem>> => supplier
    ? listSupplierTenders(contextId, page, { issuingEntityId, closingFromUtc, closingBeforeUtc, availability, sort }, signal)
    : listEntityTenders(contextId, page, status, signal),
    [supplier, contextId, page, issuingEntityId, closingFromUtc, closingBeforeUtc, availability, sort, status])
  const { state, retry } = useApiRequest(load)
  const result = state.status === 'loaded' ? state.data : undefined

  function changeFilter(key: FilterKey, value: string) {
    const next = new URLSearchParams(query)
    next.delete('page')
    if (value) next.set(key, value)
    else next.delete(key)
    setQuery(next)
  }

  function changePage(nextPage: number) {
    const next = new URLSearchParams(query)
    if (nextPage === 1) next.delete('page')
    else next.set('page', String(nextPage))
    setQuery(next)
  }

  function clearFilters() {
    const next = new URLSearchParams(query)
    for (const key of ['page', 'status', 'issuingEntityId', 'closingDate', 'availability', 'sort']) next.delete(key)
    setQuery(next)
  }

  return (
    <section className="page tender-page" data-tender-results-pending={state.status === 'loading' ? '' : undefined}>
      <header className="tender-heading">
        <h1 className="page__title">{t(supplier ? 'tenders.supplierHeading' : 'tenders.entityHeading')}</h1>
        {!supplier && hasPermission(Permissions.entityTendersCreate) ? (
          <Link className="btn btn--primary tender-button-link" to={{ pathname: `${basePath}/new`, search }}>
            {t('tenders.create')}
          </Link>
        ) : null}
      </header>

      <fieldset className="tender-panel tender-filters">
        <legend>{t('tenders.filters.title')}</legend>
        {supplier ? (
          <>
            <div className="form-field">
              <label className="form-field__label" htmlFor="tender-availability">{t('tenders.availability.label')}</label>
              <select id="tender-availability" className="form-field__input" value={availability ?? ''}
                onChange={(event) => changeFilter('availability', event.target.value)}>
                <option value="">{t('tenders.availability.All')}</option>
                <option value="Open">{t('tenders.availability.Open')}</option>
                <option value="Closed">{t('tenders.availability.Closed')}</option>
              </select>
            </div>
            <IssuerFilter supplierId={contextId} value={issuingEntityId ?? ''} onChange={(value) => changeFilter('issuingEntityId', value)} />
            <div className="form-field">
              <label className="form-field__label" htmlFor="tender-closing-date">{t('tenders.filters.closingDate')}</label>
              <input id="tender-closing-date" className="form-field__input" type="date"
                value={closing?.date ?? ''} onChange={(event) => changeFilter('closingDate', event.target.value)} />
            </div>
            <div className="form-field">
              <label className="form-field__label" htmlFor="tender-sort">{t('tenders.sort.label')}</label>
              <select id="tender-sort" className="form-field__input" value={sort ?? ''}
                onChange={(event) => changeFilter('sort', event.target.value)}>
                <option value="">{t('tenders.sort.recent')}</option>
                <option value="ClosingSoonest">{t('tenders.sort.closingSoonest')}</option>
              </select>
            </div>
          </>
        ) : (
          <div className="form-field">
            <label className="form-field__label" htmlFor="tender-status">{t('tenders.filters.status')}</label>
            <select id="tender-status" className="form-field__input" value={status ?? ''}
              onChange={(event) => changeFilter('status', event.target.value)}>
              <option value="">{t('tenders.filters.allStatuses')}</option>
              <option value="Draft">{t('tenders.status.Draft')}</option>
              <option value="Published">{t('tenders.status.Published')}</option>
            </select>
          </div>
        )}
        <button className="btn btn--secondary" type="button" aria-disabled={!hasFilters}
          onClick={() => { if (hasFilters) clearFilters() }}>
          {t('tenders.filters.clear')}
        </button>
      </fieldset>

      {state.status === 'loading' && <LoadingPanel />}
      {state.status === 'failed' && <TenderError error={state.error} retry={retry} />}
      {result && (result.items.length > 0 ? (
        <ul className="tender-list" role="list">
          {result.items.map((item) => {
            const title = translated(item.titles, locale)
            return (
              <li className="tender-list__item" key={item.id}>
                <div>
                  <h2><Link to={{ pathname: `${basePath}/${item.id}`, search }} data-tender-id={item.id}
                    lang={title?.language} dir={title ? direction(title.language) : undefined}>
                    {title?.title ?? t('tenders.untitled')}
                  </Link></h2>
                  {'entityNameEn' in item ? <p>{locale === 'ar' ? item.entityNameAr : item.entityNameEn}</p> : null}
                </div>
                <div className="tender-list__meta">
                  <span>{t('tenders.deadline')} <TenderDate value={item.submissionDeadlineUtc} exact={supplier} /></span>
                  {'status' in item ? <TenderStatusBadge status={item.status} />
                    : <SupplierTenderStatus deadline={item.submissionDeadlineUtc} now={now} />}
                </div>
              </li>
            )
          })}
        </ul>
      ) : (
        <div className="state-panel" role="status">
          <p className="state-panel__title">
            {t(page > 1 ? 'tenders.emptyPage'
              : hasFilters ? 'tenders.filters.empty' : supplier ? 'tenders.emptySupplier' : 'tenders.emptyEntity')}
          </p>
        </div>
      ))}
      <Pagination label={t('tenders.pagination')} page={page} hasNext={result?.hasNextPage ?? false}
        pending={state.status === 'loading'} onPageChange={changePage} />
    </section>
  )
}

function IssuerFilter({ supplierId, value, onChange }: {
  supplierId: string
  value: string
  onChange: (value: string) => void
}) {
  const { t, i18n } = useTranslation()
  const load = useCallback((signal: AbortSignal) => listTenderIssuers(supplierId, signal), [supplierId])
  const { state, retry } = useApiRequest(load)
  const locale = languageFor(i18n.language)
  const options = state.status === 'loaded' ? state.data.map((issuer) => ({
    id: issuer.id,
    name: locale === 'ar' ? issuer.nameAr || issuer.nameEn : issuer.nameEn || issuer.nameAr,
  })).sort((a, b) => a.name.localeCompare(b.name, locale)) : []
  const missing = value && !options.some((option) => option.id === value)

  return (
    <div className="form-field">
      <label className="form-field__label" htmlFor="tender-issuer">{t('tenders.filters.issuer')}</label>
      <select id="tender-issuer" className="form-field__input" value={value}
        disabled={state.status === 'loading'} onChange={(event) => onChange(event.target.value)}>
        <option value="">{t(state.status === 'loading' ? 'common.loading' : 'tenders.filters.allIssuers')}</option>
        {missing && <option value={value} disabled>
          {t(state.status === 'loading' ? 'common.loading' : 'tenders.filters.unavailableIssuer')}
        </option>}
        {options.map((option) => <option key={option.id} value={option.id}>{option.name}</option>)}
      </select>
      {state.status === 'failed' && (
        <div>
          <p role="alert" className="form-card__error">{t('tenders.filters.issuersFailed')}</p>
          <button className="btn btn--secondary" type="button" onClick={retry}>{t('common.retry')}</button>
        </div>
      )}
    </div>
  )
}

import { Activity, ArrowRight } from 'lucide-react'
import { useCallback } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { listPlatformAuditLogs } from '../api/platformAuditApi'
import { AuditResource } from '../components/AuditResource'
import { listEntityTenders, listSupplierTenders, type TenderPage } from '../api/tenderApi'
import { useApiRequest } from '../api/useApiRequest'
import { LoadingPanel } from '../components/LoadingPanel'
import { TenderError } from './tenders/TenderElements'
import { TenderRegister, type RegisterItem } from './tenders/TenderRegister'
import { languageFor, translated } from './tenders/tenderPresentation'
import { useTenderClock } from './tenders/useTenderClock'
import '../styles/operations.css'

function PanelHeading({ title, to, id }: { title: string; to?: string; id?: string }) {
  const { t } = useTranslation()
  return (
    <div className="panel-heading">
      <h2 id={id}>
        {id === 'timeline' && <Activity size={17} />}
        {title}
      </h2>
      {to && (
        <Link to={to} aria-label={t('command.view') + ' · ' + title}>
          {t('command.view')} <ArrowRight size={16} className="forward" />
        </Link>
      )}
    </div>
  )
}

function StatusSummary({
  items,
  now,
  path,
  supplier,
}: {
  items: RegisterItem[]
  now: number
  path: string
  supplier: boolean
}) {
  const { t, i18n } = useTranslation()
  const drafts = items.filter((item) => 'status' in item && item.status === 'Draft').length
  const open = items.filter((item) => Date.parse(item.submissionDeadlineUtc) > now).length
  const metrics = supplier
    ? [
        { label: t('tenders.availability.Open'), count: open, query: '?availability=Open' },
        { label: t('tenders.availability.Closed'), count: items.length - open, query: '?availability=Closed' },
      ]
    : [
        { label: t('tenders.status.Published'), count: items.length - drafts, query: '?status=Published' },
        { label: t('command.evaluation') },
        { label: t('tenders.status.Draft'), count: drafts, query: '?status=Draft' },
        { label: t('command.awarded') },
      ]
  const format = new Intl.NumberFormat(i18n.language, { minimumIntegerDigits: 2 })
  return (
    <div className="summary">
      {metrics.map(({ label, count, query }) =>
        count === undefined ? (
          <div key={label}>
            <strong>—</strong>
            <div>
              {label}
              <small>{t('command.unavailable')}</small>
            </div>
          </div>
        ) : (
          <Link key={label} to={path + query}>
            <strong>{format.format(count)}</strong>
            <div>
              {label}
              <div className="segments" aria-hidden>
                {items.map((item, i) => (
                  <i key={item.id} className={i < count ? 'filled' : ''} />
                ))}
              </div>
            </div>
          </Link>
        ),
      )}
    </div>
  )
}

function TenderTimeline({ items, now, path }: { items: RegisterItem[]; now: number; path: string }) {
  const { t, i18n } = useTranslation()
  const locale = languageFor(i18n.language)
  const upcoming = items
    .filter(
      (item) =>
        (!('status' in item) || item.status === 'Published') && Date.parse(item.submissionDeadlineUtc) > now,
    )
    .sort((a, b) => Date.parse(a.submissionDeadlineUtc) - Date.parse(b.submissionDeadlineUtc))
    .slice(0, 5)
  const last = upcoming.at(-1)
  const span = last ? Date.parse(last.submissionDeadlineUtc) - now : 0
  const format = new Intl.DateTimeFormat(
    locale,
    span < 86400000
      ? { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }
      : { day: 'numeric', month: 'short' },
  )
  return (
    <section className="panel">
      <PanelHeading id="timeline" title={t('command.timeline')} to={path} />
      {!last ? (
        <p>{t('command.none')}</p>
      ) : (
        <>
          <div className="axis" aria-hidden>
            {[0, 1, 2, 3, 4].map((n) => (
              <span key={n}>{format.format(now + (span * n) / 4)}</span>
            ))}
          </div>
          {upcoming.map((item) => {
            const date = Date.parse(item.submissionDeadlineUtc)
            const title = translated(item.titles, locale)?.title ?? t('tenders.untitled')
            return (
              <Link className="track" key={item.id} to={path + '/' + item.id} title={title}>
                <span>
                  <bdi>{title}</bdi>
                </span>
                <div>
                  <i style={{ width: ((date - now) / span) * 100 + '%' }} />
                </div>
                <time dateTime={item.submissionDeadlineUtc}>{format.format(date)}</time>
              </Link>
            )
          })}
        </>
      )}
    </section>
  )
}

function AuditEvents() {
  const { t, i18n } = useTranslation()
  const load = useCallback((signal: AbortSignal) => listPlatformAuditLogs(1, 5, signal), [])
  const { state, retry } = useApiRequest(load)
  if (state.status === 'loading') return <LoadingPanel />
  if (state.status === 'failed')
    return (
      <>
        <p role="alert">{t('command.failure')}</p>
        <button className="btn" onClick={retry}>
          {t('common.retry')}
        </button>
      </>
    )
  const format = new Intl.DateTimeFormat(i18n.language, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
  return state.data.items.length ? (
    <ul className="feed">
      {state.data.items.slice(0, 5).map((row) => (
        <li key={row.id}>
          <div>
            <bdi>{t('command.events.' + row.action, { defaultValue: t('platform.audit.unknownEvent') })}</bdi>
            <small>
              <AuditResource row={row} />
            </small>
          </div>
          <time dateTime={row.occurredAtUtc} title={new Date(row.occurredAtUtc).toLocaleString(i18n.language)}>
            {format.format(new Date(row.occurredAtUtc))}
          </time>
        </li>
      ))}
    </ul>
  ) : (
    <p>{t('command.noActivity')}</p>
  )
}

export function ActivityFeed({ allowed }: { allowed: boolean }) {
  const { t } = useTranslation()
  return (
    <section className="panel">
      <PanelHeading title={t('command.activity')} to={allowed ? '/platform/audit' : undefined} />
      {allowed ? <AuditEvents /> : <p>{t('command.restricted')}</p>}
    </section>
  )
}

export function Operations({
  id,
  supplier,
  issuer,
  audit,
}: {
  id: string
  supplier: boolean
  issuer: string
  audit: boolean
}) {
  const { t, i18n } = useTranslation()
  const now = useTenderClock()
  const path = supplier ? '/supplier/tenders' : '/entity/tenders'
  const load = useCallback(
    (signal: AbortSignal): Promise<TenderPage<RegisterItem>> =>
      supplier ? listSupplierTenders(id, 1, {}, signal) : listEntityTenders(id, 1, undefined, signal),
    [id, supplier],
  )
  const { state, retry } = useApiRequest(load)
  const data = state.status === 'loaded' ? state.data : undefined
  return (
    <div className="operations">
      {state.status === 'loading' && <LoadingPanel />}
      {state.status === 'failed' && <TenderError error={state.error} retry={retry} />}
      {data && (
        <>
          {data.hasNextPage && (
            <p>{t('command.scope', { count: data.items.length.toLocaleString(i18n.language) })}</p>
          )}
          <StatusSummary items={data.items} path={path} supplier={supplier} now={now} />
        </>
      )}
      <div className={data ? 'monitor' : undefined}>
        {data && <TenderTimeline items={data.items} now={now} path={path} />}
        <ActivityFeed allowed={audit} />
      </div>
      {data && (
        <section className="register-panel panel">
          <PanelHeading title={t('command.register')} id="register" to={path} />
          {data.items.length ? (
            <TenderRegister
              items={data.items.slice(0, 6)}
              basePath={path}
              issuer={issuer}
              now={now}
              labelledBy="register"
            />
          ) : (
            <p>{t(supplier ? 'tenders.emptySupplier' : 'tenders.emptyEntity')}</p>
          )}
        </section>
      )}
    </div>
  )
}

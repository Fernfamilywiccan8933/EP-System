import { useTenderClock } from './tenders/useTenderClock'
import { Plus } from 'lucide-react'
import { Operations, ActivityFeed } from './Operations'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { useActiveOrganization } from '../auth/organizations'
import { workspaceActions } from '../auth/workspaceActions'

function LocalClock() {
  const { i18n } = useTranslation()
  const now = new Date(useTenderClock())
  return (
    <time dateTime={now.toISOString()}>
      {now.toLocaleString(i18n.language, {
        day: 'numeric',
        month: 'short',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
        timeZoneName: 'short',
      })}
    </time>
  )
}

export function HomePage() {
  const { t, i18n } = useTranslation()
  const { capabilities, needsContextSelection } = useAuth()
  const organization = useActiveOrganization(i18n.language)
  const { canCreateTender, links } = workspaceActions(capabilities)

  const primaryLink = links.find((link) => link.scope === organization?.kind) ?? links[0]
  let primary = primaryLink && { to: primaryLink.to, label: primaryLink.homeLabel }
  if (needsContextSelection) {
    primary = { to: '/context', label: 'context.chooseOrganization' }
  } else if (canCreateTender) {
    primary = { to: '/entity/tenders/new', label: 'tenders.create' }
  }
  const otherLinks = links.filter((link) => link.to !== primary?.to)

  const audit = links.some((link) => link.to === '/platform/audit')
  const showTenders = organization && links.some((link) => link.to === '/' + organization.kind + '/tenders')
  return (
    <section className="page">
      <div className="page-heading">
        <div>
          <h1 className="page__title">{t('command.overview')}</h1>
          <div className="home-context">
            <h2>
              <bdi>
                {organization?.name ?? t(needsContextSelection ? 'context.noneSelected' : 'context.platformOnly')}
              </bdi>
            </h2>
            {organization && <LocalClock />}
            {needsContextSelection && <p>{t('context.promptBanner')}</p>}
            {!primary && <p>{t('home.noActions')}</p>}
          </div>
        </div>
        {primary && (
          <Link to={primary.to} className="btn btn--primary">
            {canCreateTender && !needsContextSelection && <Plus size={17} />}
            {t(primary.label)}
          </Link>
        )}
      </div>
      {showTenders ? (
        <Operations
          key={organization.id}
          id={organization.id}
          supplier={organization.kind === 'supplier'}
          issuer={organization.name}
          audit={audit}
        />
      ) : (
        audit && <ActivityFeed allowed />
      )}
      {otherLinks.length > 0 && (
        <section className="home-actions" aria-labelledby="home-actions-heading">
          <h2 id="home-actions-heading">{t('home.availableActions')}</h2>
          <ul role="list">
            {otherLinks.map((link) => (
              <li key={link.to}>
                <Link to={link.to} className="btn btn--secondary home-action">
                  {t(link.homeLabel)}
                </Link>
              </li>
            ))}
          </ul>
        </section>
      )}
    </section>
  )
}

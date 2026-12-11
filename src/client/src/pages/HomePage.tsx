import { useEffect, useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { useActiveOrganization } from '../auth/organizations'
import { workspaceActions } from '../auth/workspaceActions'

export function HomePage() {
  const { t, i18n } = useTranslation()
  const { capabilities, needsContextSelection } = useAuth()
  const organization = useActiveOrganization(i18n.language)
  const { canCreateTender, links } = workspaceActions(capabilities)
  const heading = useRef<HTMLHeadingElement>(null)
  const { state } = useLocation()

  useEffect(() => {
    if (state?.organizationChanged) heading.current?.focus()
  }, [state])

  const primaryLink = links.find((link) => link.scope === organization?.kind) ?? links[0]
  let primary = primaryLink && { to: primaryLink.to, label: primaryLink.homeLabel }
  if (needsContextSelection) {
    primary = { to: '/context', label: 'context.chooseOrganization' }
  } else if (canCreateTender) {
    primary = { to: '/entity/tenders/new', label: 'tenders.create' }
  }
  const otherLinks = links.filter((link) => link.to !== primary?.to)

  return (
    <section className="page">
      <h1 ref={heading} tabIndex={-1} className="page__title">{t('home.welcome')}</h1>
      <div className="home-context">
        <div className="home-context__details">
          {organization ? (
            <>
              <p>{t(organization.kind === 'entity' ? 'context.badgeEntity' : 'context.badgeSupplier')}</p>
              <h2><bdi>{organization.name}</bdi></h2>
            </>
          ) : (
            <>
              <h2>{t(needsContextSelection ? 'context.noneSelected' : 'context.platformOnly')}</h2>
              {needsContextSelection && <p>{t('context.promptBanner')}</p>}
            </>
          )}
          {!primary && <p>{t('home.noActions')}</p>}
        </div>
        {primary && <Link to={primary.to} className="btn btn--primary home-action">{t(primary.label)}</Link>}
      </div>

      {otherLinks.length > 0 && (
        <section className="home-actions" aria-labelledby="home-actions-heading">
          <h2 id="home-actions-heading">{t('home.availableActions')}</h2>
          <ul role="list">
            {otherLinks.map((link) => (
              <li key={link.to}>
                <Link to={link.to} className="btn btn--secondary home-action">{t(link.homeLabel)}</Link>
              </li>
            ))}
          </ul>
        </section>
      )}
    </section>
  )
}

import { useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { NavLink, Outlet } from 'react-router-dom'
import { canAccessPlatformEntities, Permissions } from '../api/permissions'
import { useAuth } from '../auth/AuthContext'
import { ContextBadge } from './ContextBadge'
import { LanguageSwitcher } from './LanguageSwitcher'
import { UserMenu } from './UserMenu'

function navClassName({ isActive }: { isActive: boolean }): string {
  return `shell-nav__link${isActive ? ' shell-nav__link--active' : ''}`
}

export function AppShell() {
  const { t } = useTranslation()
  const main = useRef<HTMLElement>(null)
  const { capabilities, hasPermission, needsContextSelection } = useAuth()

  const permissions = capabilities?.permissions ?? []
  const showPlatformEntities = canAccessPlatformEntities(permissions)
  const showGrants = hasPermission(Permissions.platformCrossEntityGrantManage)
  const showEntityAdmin =
    hasPermission(Permissions.entityUsersManage) &&
    Boolean(capabilities?.activeGovernmentEntityId)
  const showSupplierAdmin =
    hasPermission(Permissions.supplierUsersManage) &&
    Boolean(capabilities?.supplierOrganizationId)
  const showPlatformAudit = hasPermission(Permissions.platformAuditRead)
  const showEntityTenders = Boolean(capabilities?.activeGovernmentEntityId) &&
    (hasPermission(Permissions.entityTendersCreate) || hasPermission(Permissions.entityTendersPublish))
  const showSupplierTenders = Boolean(capabilities?.supplierOrganizationId) && hasPermission(Permissions.supplierTendersViewPublished)

  return (
    <div className="shell">
      <a className="shell__skip-link" href="#main-content" onClick={(event) => {
        event.preventDefault()
        main.current?.focus()
      }}>{t('nav.skipToMain')}</a>
      <header className="shell__header">
        <div className="shell__brand">
          <NavLink to="/" className="shell__title-link">
            {t('app.title')}
          </NavLink>
          <ContextBadge />
        </div>
        <div className="shell__toolbar">
          <LanguageSwitcher />
          <UserMenu />
        </div>
      </header>

      {needsContextSelection ? (
        <p className="shell__notice" role="status">
          {t('context.promptBanner')}{' '}
          <NavLink to="/context">{t('context.openPicker')}</NavLink>
        </p>
      ) : null}

      <div className="shell__body">
        <nav className="shell-nav" aria-label={t('nav.primary')}>
          <ul className="shell-nav__list">
            <li>
              <NavLink to="/" className={navClassName} end>
                {t('nav.home')}
              </NavLink>
            </li>
            <li>
              <NavLink to="/context" className={navClassName}>
                {t('nav.context')}
              </NavLink>
            </li>
            {showEntityTenders ? <li><NavLink to="/entity/tenders" className={navClassName}>{t('nav.entityTenders')}</NavLink></li> : null}
            {showSupplierTenders ? <li><NavLink to="/supplier/tenders" className={navClassName}>{t('nav.supplierTenders')}</NavLink></li> : null}
            {showPlatformEntities ? (
              <li>
                <NavLink to="/platform/entities" className={navClassName}>
                  {t('nav.platformEntities')}
                </NavLink>
              </li>
            ) : null}
            {showGrants ? (
              <li>
                <NavLink to="/platform/grants" className={navClassName}>
                  {t('nav.crossEntityGrants')}
                </NavLink>
              </li>
            ) : null}
            {showEntityAdmin ? (
              <li>
                <NavLink to="/entity/memberships" className={navClassName}>
                  {t('nav.entityMemberships')}
                </NavLink>
              </li>
            ) : null}
            {showSupplierAdmin ? (
              <li>
                <NavLink to="/supplier/memberships" className={navClassName}>
                  {t('nav.supplierMemberships')}
                </NavLink>
              </li>
            ) : null}
            {showPlatformAudit ? (
              <li>
                <NavLink to="/platform/audit" className={navClassName}>
                  {t('nav.platformAudit')}
                </NavLink>
              </li>
            ) : null}
          </ul>
        </nav>

        <main ref={main} id="main-content" className="shell__main" tabIndex={-1}>
          <Outlet />
        </main>
      </div>
    </div>
  )
}

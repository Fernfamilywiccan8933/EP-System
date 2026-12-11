import { useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { NavLink, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { workspaceActions } from '../auth/workspaceActions'
import { ContextBadge } from './ContextBadge'
import { LanguageSwitcher } from './LanguageSwitcher'
import { UserMenu } from './UserMenu'

function navClassName({ isActive }: { isActive: boolean }): string {
  return `shell-nav__link${isActive ? ' shell-nav__link--active' : ''}`
}

export function AppShell() {
  const { t } = useTranslation()
  const main = useRef<HTMLElement>(null)
  const { capabilities, needsContextSelection } = useAuth()
  const { links } = workspaceActions(capabilities)
  const { pathname } = useLocation()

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

      {needsContextSelection && pathname !== '/' && pathname !== '/context' ? (
        <p className="shell__notice" role="status">
          {t('context.promptBanner')}{' '}
          <NavLink to="/context">{t('context.chooseOrganization')}</NavLink>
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
            {links.map((link) => (
              <li key={link.to}>
                <NavLink to={link.to} className={navClassName}>{t(link.navLabel)}</NavLink>
              </li>
            ))}
          </ul>
        </nav>

        <main ref={main} id="main-content" className="shell__main" tabIndex={-1}>
          <Outlet />
        </main>
      </div>
    </div>
  )
}

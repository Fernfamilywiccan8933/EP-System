import { useRef, useState } from 'react'
import {
  Activity,
  Bell,
  Building2,
  Files,
  Handshake,
  LayoutDashboard,
  LogIn,
  Menu,
  ScrollText,
  Search,
  Users,
  X,
  type LucideIcon,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { workspaceActions } from '../auth/workspaceActions'
import { ContextBadge } from './ContextBadge'
import { LanguageSwitcher } from './LanguageSwitcher'
import { UserMenu } from './UserMenu'
import '../styles/shell.css'

const icons: Record<string, LucideIcon> = {
  '/': LayoutDashboard,
  '/context': LogIn,
  '/platform/entities': Building2,
  '/platform/grants': Handshake,
  '/platform/user-enrollment': Users,
  '/platform/audit': ScrollText,
  '/entity/memberships': Users,
  '/supplier/memberships': Users,
  '/entity/tenders': Files,
  '/supplier/tenders': Files,
  '/supplier/notifications': Bell,
}

type Destination = { to: string; navLabel: string }

function PageSearch({ pages }: { pages: Destination[] }) {
  const { t } = useTranslation()
  const [query, setQuery] = useState('')
  const matches = pages.filter((page) => t(page.navLabel).toLowerCase().includes(query.trim().toLowerCase()))
  return (
    <div
      className="quick"
      onBlur={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget)) setQuery('')
      }}
      onKeyDown={(event) => {
        if (event.key === 'Escape') setQuery('')
        if (event.key === 'Enter' && event.target instanceof HTMLInputElement)
          event.currentTarget.querySelector('a')?.click()
      }}
    >
      <Search size={17} />
      <input
        type="search"
        value={query}
        placeholder={t('command.search')}
        aria-label={t('command.search')}
        onChange={(event) => setQuery(event.target.value)}
      />
      {query.trim() && (
        <div className="quick-results">
          {matches.map((page) => (
            <Link key={page.to} to={page.to} onClick={() => setQuery('')}>
              {t(page.navLabel)}
            </Link>
          ))}
          {!matches.length && <p role="status">{t('command.noPages')}</p>}
        </div>
      )}
    </div>
  )
}

export function AppShell() {
  const { t } = useTranslation()
  const main = useRef<HTMLElement>(null)
  const drawer = useRef<HTMLDialogElement>(null)
  const { user, capabilities, needsContextSelection } = useAuth()
  const { links, canCreateTender } = workspaceActions(capabilities)
  const { pathname } = useLocation()
  const pages = [{ to: '/', navLabel: 'nav.home' }, ...links, { to: '/context', navLabel: 'nav.context' }]
  const navigation = (
    <nav aria-label={t('nav.primary')} className="shell-nav">
      {pages.map(({ to, navLabel }) => {
        const Icon = icons[to] ?? Files
        return (
          <NavLink key={to} to={to} end={to === '/'} onClick={() => drawer.current?.close()}>
            <Icon size={17} aria-hidden />
            {t(navLabel)}
          </NavLink>
        )
      })}
    </nav>
  )

  return (
    <div className="shell">
      <a
        className="shell__skip-link"
        href="#main-content"
        onClick={(event) => {
          event.preventDefault()
          main.current?.focus()
        }}
      >
        {t('nav.skipToMain')}
      </a>
      <header className="shell__header">
        <button
          className="mobile"
          aria-label={t('nav.primary')}
          aria-haspopup="dialog"
          onClick={() => drawer.current?.showModal()}
        >
          <Menu size={19} />
        </button>
        <Link to="/" className="brand" aria-label={t('app.title')}>
          <Activity size={36} />
          <span>
            <small>{t('command.brand')}</small>
            {t('command.product')}
          </span>
        </Link>
        <ContextBadge />
        <PageSearch
          pages={canCreateTender ? [...pages, { to: '/entity/tenders/new', navLabel: 'tenders.create' }] : pages}
        />
        <LanguageSwitcher />
        <UserMenu />
      </header>
      <aside>{navigation}</aside>
      <dialog ref={drawer} aria-label={t('nav.primary')} className="drawer">
        <button aria-label={t('command.close')} onClick={() => drawer.current?.close()}>
          <X />
        </button>
        <p>
          <bdi dir="ltr">{user?.email}</bdi>
        </p>
        {navigation}
        <LanguageSwitcher />
      </dialog>
      <main ref={main} id="main-content" className="shell__main" tabIndex={-1}>
        {needsContextSelection && pathname !== '/' && pathname !== '/context' && (
          <p className="shell__notice" role="status">
            {t('context.promptBanner')} <Link to="/context">{t('context.chooseOrganization')}</Link>
          </p>
        )}
        <Outlet />
      </main>
    </div>
  )
}

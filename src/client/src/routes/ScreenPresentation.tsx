import { useEffect, useLayoutEffect, useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { matchPath, Outlet, useLocation } from 'react-router-dom'

function returningTender(previousPath: string, nextPath: string) {
  const list = matchPath('/:scope/tenders', nextPath)
  const scope = list?.params.scope?.toLowerCase()
  if (scope !== 'entity' && scope !== 'supplier') return undefined

  const detail = matchPath(`/${scope}/tenders/:tenderId`, previousPath)
  return detail?.params.tenderId === 'new' ? undefined : detail?.params.tenderId
}

export function ScreenPresentation() {
  const { t } = useTranslation()
  const appTitle = t('app.title')
  const { pathname } = useLocation()
  const content = useRef<HTMLDivElement>(null)
  const previousPath = useRef(pathname)

  useEffect(() => {
    const root = content.current
    if (!root) return

    function updateTitle() {
      const heading = root?.querySelector<HTMLElement>('main h1')
      const screenTitle = heading?.dataset.browserTitle ?? heading?.textContent?.trim()
      document.title = screenTitle && screenTitle !== appTitle ? `${screenTitle} | ${appTitle}` : appTitle
    }

    updateTitle()
    const observer = new MutationObserver(updateTitle)
    observer.observe(root, { subtree: true, childList: true, characterData: true, attributeFilter: ['data-browser-title'] })
    return () => observer.disconnect()
  }, [appTitle])

  useLayoutEffect(() => {
    const root = content.current
    const from = previousPath.current
    previousPath.current = pathname
    if (!root || from === pathname) return
    const tenderId = returningTender(from, pathname)

    function focusDestination() {
      const main = root?.querySelector('main')
      const heading = main?.querySelector('h1')
      if (!main || !heading || (tenderId && main.querySelector('[data-tender-results-pending]'))) return false

      const link = tenderId && Array.from(main.querySelectorAll<HTMLAnchorElement>('a[data-tender-id]'))
        .find((item) => item.dataset.tenderId === tenderId)
      if (!link && !heading.hasAttribute('tabindex')) heading.tabIndex = -1
      const target = link || heading
      target.focus()
      return true
    }

    if (focusDestination()) return

    // Details and tender list results may render after the navigation has committed.
    const observer = new MutationObserver(() => { if (focusDestination()) stopWaiting() })
    function stopWaiting() {
      observer.disconnect()
      root?.removeEventListener('focusin', stopWaiting)
    }
    observer.observe(root, { subtree: true, childList: true, attributeFilter: ['data-tender-results-pending'] })
    root.addEventListener('focusin', stopWaiting)
    return stopWaiting
  }, [pathname])

  return <div ref={content}><Outlet /></div>
}

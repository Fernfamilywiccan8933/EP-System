import { screen, cleanup, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Permissions } from './api/permissions'
import { renderTestApp as renderApp } from './test/renderTestApp'
import i18n, {
  LOCALE_STORAGE_KEY,
  applyDocumentDirection,
  changeAppLocale,
  initI18n,
} from './i18n/i18n'

beforeEach(() => {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL) => {
      const url = typeof input === 'string' ? input : input.toString()
      if (url.includes('/api/auth/refresh')) {
        return new Response(null, { status: 401 })
      }
      return new Response(null, { status: 404 })
    }),
  )
})

afterEach(() => {
  vi.unstubAllGlobals()
  cleanup()
  localStorage.clear()
  document.documentElement.lang = 'en'
  document.documentElement.dir = 'ltr'
})

describe('Login page', () => {
  beforeEach(() => {
    localStorage.clear()
    document.documentElement.lang = 'en'
    document.documentElement.dir = 'ltr'
    void i18n.changeLanguage('en')
    window.history.pushState({}, '', '/login')
  })

  it('renders email and password fields in English', async () => {
    renderApp()
    await waitFor(() => {
      expect(screen.getByLabelText(/email/i)).toBeInTheDocument()
    })
    expect(screen.getByLabelText(/password/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'E-Procurement System',
    )
  })
})

describe('Bilingual shell', () => {
  beforeEach(() => {
    localStorage.clear()
    document.documentElement.lang = 'en'
    document.documentElement.dir = 'ltr'
    void i18n.changeLanguage('en')
    window.history.pushState({}, '', '/login')
  })

  it('shows Arabic text when switched to Arabic on login', async () => {
    const user = userEvent.setup()
    renderApp()
    await waitFor(() => {
      expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument()
    })
    await user.click(screen.getByRole('button', { name: 'Arabic' }))
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'نظام المشتريات الإلكترونية',
    )
    expect(screen.getByRole('button', { name: /تسجيل الدخول/ })).toBeInTheDocument()
  })

  it('sets lang and dir to ar and rtl when Arabic is selected', async () => {
    const user = userEvent.setup()
    renderApp()
    await waitFor(() => {
      expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument()
    })
    await user.click(screen.getByRole('button', { name: 'Arabic' }))
    expect(document.documentElement.lang).toBe('ar')
    expect(document.documentElement.dir).toBe('rtl')
  })

  it('sets lang and dir to en and ltr when English is selected', async () => {
    const user = userEvent.setup()
    await changeAppLocale('ar')
    renderApp()
    await waitFor(() => {
      expect(screen.getByRole('button', { name: /تسجيل الدخول/ })).toBeInTheDocument()
    })
    await user.click(screen.getByRole('button', { name: 'English' }))
    expect(document.documentElement.lang).toBe('en')
    expect(document.documentElement.dir).toBe('ltr')
  })

  it('restores saved locale when the application reinitializes', async () => {
    localStorage.setItem(LOCALE_STORAGE_KEY, 'ar')
    initI18n()
    applyDocumentDirection('ar')
    await i18n.changeLanguage('ar')
    renderApp()
    await waitFor(() => {
      expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
        'نظام المشتريات الإلكترونية',
      )
    })
    expect(document.documentElement.lang).toBe('ar')
    expect(document.documentElement.dir).toBe('rtl')
  })
})

describe('Sign-in destination', () => {
  const supplierId = '81438d39-a7af-4688-92f4-90a25d33c5aa'
  const entityId = '41d6d88b-3785-49f7-a790-3f653f33a855'
  const bookmark = '/supplier/tenders?page=2&availability=Open#catalog'

  function setupSession(initial: 'supplier' | 'pending' | 'denied', alreadySignedIn = false) {
    let signedIn = alreadySignedIn
    let email = 'buyer@example.test'
    let context: 'supplier' | 'entity' | 'pending' | 'denied' = initial
    const requests: URLSearchParams[] = []
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const { pathname, searchParams } = new URL(input.toString(), 'http://localhost')
      if (pathname === '/api/auth/logout') {
        signedIn = false
        return new Response(null, { status: 204 })
      }
      if (pathname === '/api/auth/login') {
        signedIn = true
        email = JSON.parse(String(init?.body)).email
        if (email === 'admin@example.test') context = 'denied'
        if (email === 'new-member@example.test') context = 'pending'
      }
      const session = {
        activeGovernmentEntityId: context === 'entity' ? entityId : null,
        supplierOrganizationId: context === 'supplier' ? supplierId : null,
      }
      if (pathname === '/api/auth/context/supplier') context = 'supplier'
      if (pathname === '/api/auth/refresh' || pathname === '/api/auth/login' || pathname === '/api/auth/context/supplier') {
        return signedIn ? Response.json({ accessToken: 'token', csrfToken: 'csrf' }) : new Response(null, { status: 401 })
      }
      if (pathname === '/api/auth/me') return Response.json({ ...session, id: email, email })
      if (pathname === '/api/me/capabilities') {
        return Response.json({ ...session, permissions: context === 'supplier' ? [Permissions.supplierTendersViewPublished] : [] })
      }
      if (pathname === '/api/auth/me/entity-memberships') return Response.json([])
      if (pathname === '/api/auth/me/supplier-memberships') {
        return Response.json(context === 'denied' ? [] : [{
          membershipId: 'membership', supplierId, supplierCode: 'SUP', legalName: 'Atlas', legalNameAr: 'أطلس', status: 'Active',
        }])
      }
      if (pathname.endsWith('/tenders/issuers')) return Response.json([])
      if (pathname.endsWith('/tenders')) {
        requests.push(searchParams)
        return Response.json({ items: [], hasNextPage: false })
      }
      return new Response(null, { status: 404 })
    }))
    return requests
  }

  it.each(['admin@example.test', 'new-member@example.test'])('opens Home after signing out and signing in as %s', async (email) => {
    await changeAppLocale('en')
    setupSession('supplier', true)
    window.history.replaceState({}, '', bookmark)
    renderApp()
    const user = userEvent.setup()
    expect(await screen.findByRole('heading', { name: 'Published tenders' })).toBeVisible()
    await user.click(screen.getByRole('button', { name: 'Sign out' }))

    await user.type(await screen.findByLabelText('Email'), email)
    expect(location.pathname + location.search + location.hash).toBe('/login')
    await user.type(screen.getByLabelText('Password'), 'test-password')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'Operations overview' })).toBeVisible()
    expect(location.pathname + location.search + location.hash).toBe('/')
  })

  it.each(['supplier', 'pending'] as const)('recovers the entire bookmarked URL after sign-in from %s', async (scenario) => {
    await changeAppLocale('en')
    const requests = setupSession(scenario)
    window.history.replaceState({}, '', bookmark)
    renderApp()
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Email'), 'buyer@example.test')
    expect(new URLSearchParams(location.search).get('returnTo')).toBe(bookmark)
    await user.type(screen.getByLabelText('Password'), 'test-password')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    if (scenario === 'pending') {
      const choice = await screen.findByRole('button', { name: 'Use this supplier: Atlas' })
      expect(new URLSearchParams(location.search).get('returnTo')).toBe(bookmark)
      await user.click(choice)
    }

    expect(await screen.findByRole('heading', { name: 'Published tenders' })).toBeVisible()
    await waitFor(() => expect(requests.at(-1)?.toString()).toBe('page=2&availability=Open'))
    expect(location.pathname + location.search + location.hash).toBe(bookmark)
    expect(screen.getByLabelText('Availability')).toHaveValue('Open')
  })

  it('explains a forbidden destination and offers Home', async () => {
    await changeAppLocale('en')
    const requests = setupSession('denied')
    window.history.replaceState({}, '', bookmark)
    renderApp()
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Email'), 'buyer@example.test')
    await user.type(screen.getByLabelText('Password'), 'test-password')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeVisible()
    const home = screen.getByRole('link', { name: 'Continue to Home' })
    expect(home).toHaveAttribute('href', '/')
    expect(requests).toHaveLength(0)
    await user.click(home)
    expect(await screen.findByRole('heading', { name: 'Operations overview' })).toBeVisible()
  })
})

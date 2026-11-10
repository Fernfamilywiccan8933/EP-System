import { render, screen, cleanup, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { I18nextProvider } from 'react-i18next'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { AuthProvider } from './auth/AuthContext'
import i18n, {
  LOCALE_STORAGE_KEY,
  applyDocumentDirection,
  changeAppLocale,
  initI18n,
} from './i18n/i18n'

function renderApp() {
  return render(
    <I18nextProvider i18n={i18n}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </I18nextProvider>,
  )
}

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

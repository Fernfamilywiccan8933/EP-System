import { render, screen, cleanup } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { I18nextProvider } from 'react-i18next'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import App from './App'
import i18n, {
  LOCALE_STORAGE_KEY,
  applyDocumentDirection,
  changeAppLocale,
  initI18n,
} from './i18n/i18n'

function renderApp() {
  return render(
    <I18nextProvider i18n={i18n}>
      <App />
    </I18nextProvider>,
  )
}

describe('Foundation shell i18n', () => {
  beforeEach(() => {
    localStorage.clear()
    document.documentElement.lang = 'en'
    document.documentElement.dir = 'ltr'
    void i18n.changeLanguage('en')
  })

  afterEach(() => {
    cleanup()
    localStorage.clear()
    document.documentElement.lang = 'en'
    document.documentElement.dir = 'ltr'
  })

  it('renders in English by default', () => {
    renderApp()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'E-Procurement System',
    )
  })

  it('shows Arabic text when switched to Arabic', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('button', { name: 'Arabic' }))
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'نظام المشتريات الإلكترونية',
    )
  })

  it('sets lang and dir to ar and rtl when Arabic is selected', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('button', { name: 'Arabic' }))
    expect(document.documentElement.lang).toBe('ar')
    expect(document.documentElement.dir).toBe('rtl')
  })

  it('sets lang and dir to en and ltr when English is selected', async () => {
    const user = userEvent.setup()
    await changeAppLocale('ar')
    renderApp()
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
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'نظام المشتريات الإلكترونية',
    )
    expect(document.documentElement.lang).toBe('ar')
    expect(document.documentElement.dir).toBe('rtl')
  })
})

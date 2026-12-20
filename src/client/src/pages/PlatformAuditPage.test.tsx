import { cleanup, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { I18nextProvider } from 'react-i18next'
import { afterEach, expect, it, vi } from 'vitest'
import i18n, { changeAppLocale } from '../i18n/i18n'
import { PlatformAuditPage } from './PlatformAuditPage'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  localStorage.clear()
})

const copy = {
  en: { navigation: 'Audit log pages', previous: 'Previous', next: 'Next' },
  ar: { navigation: 'صفحات سجل التدقيق', previous: 'السابق', next: 'التالي' },
}

it.each(['en', 'ar'] as const)('reaches audit entry 51 by keyboard in %s', async (locale) => {
  await changeAppLocale(locale)
  const user = userEvent.setup()
  const pages: number[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
    const { searchParams } = new URL(input.toString(), 'http://localhost')
    const page = Number(searchParams.get('page'))
    const pageSize = Number(searchParams.get('pageSize'))
    pages.push(page)
    const start = (page - 1) * pageSize
    const items = Array.from({ length: Math.min(pageSize, 51 - start) }, (_, index) => {
      const ordinal = start + index + 1
      return { id: String(ordinal), occurredAtUtc: '2026-12-10T12:00:00Z', action: 'platform.entity.created',
        resourceType: 'GovernmentEntity', resourceId: `audit-entry-${ordinal}`,
        resource: { subject: { nameEn: `Ministry ${ordinal}`, nameAr: `الوزارة ${ordinal}` } } }
    })
    return Response.json({ page, pageSize, totalCount: 51, items })
  }))
  render(<I18nextProvider i18n={i18n}><PlatformAuditPage /></I18nextProvider>)

  const labels = copy[locale]
  const format = new Intl.NumberFormat(locale)
  const first = locale === 'ar' ? `الصفحة ${format.format(1)} من ${format.format(2)}` : 'Page 1 of 2'
  const second = locale === 'ar' ? `الصفحة ${format.format(2)} من ${format.format(2)}` : 'Page 2 of 2'
  const navigation = within(screen.getByRole('navigation', { name: labels.navigation }))
  const previous = navigation.getByRole('button', { name: labels.previous })
  const next = navigation.getByRole('button', { name: labels.next })
  const name = (ordinal: number) => locale === 'ar' ? `الوزارة ${ordinal}` : `Ministry ${ordinal}`
  const entity = await screen.findByText(name(50))
  expect(entity).toBeVisible()
  expect(screen.queryByText(name(51))).not.toBeInTheDocument()
  const row = within(entity.closest('tr')!)
  expect(row.getByText('audit-entry-50')).not.toBeVisible()
  await user.click(row.getByText(locale === 'ar' ? 'عرض التفاصيل' : 'View details'))
  expect(row.getByText('audit-entry-50')).toBeVisible()
  expect(row.getByText('platform.entity.created')).toBeVisible()
  expect(navigation.getByRole('status')).toHaveTextContent(first)
  expect(previous).toHaveAttribute('aria-disabled', 'true')
  previous.focus()
  await user.tab()
  expect(next).toHaveFocus()
  await user.keyboard('{Enter}')

  expect(await screen.findByText(name(51))).toBeVisible()
  expect(navigation.getByRole('status')).toHaveTextContent(second)
  expect(next).toHaveFocus()
  expect(next).toHaveAttribute('aria-disabled', 'true')
  await user.keyboard('{Enter}')
  await user.tab({ shift: true })
  expect(previous).toHaveFocus()
  await user.keyboard(' ')
  expect(await screen.findByText(name(50))).toBeVisible()
  expect(pages).toEqual([1, 2, 1])
})

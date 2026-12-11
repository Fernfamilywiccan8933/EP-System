import { cleanup, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { I18nextProvider } from 'react-i18next'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from '../App'
import { Permissions } from '../api/permissions'
import { AuthProvider } from '../auth/AuthContext'
import i18n, { changeAppLocale } from '../i18n/i18n'

type Workspace = 'entity' | 'supplier' | 'platform' | 'pending'

const entity = {
  membershipId: 'entity-membership', governmentEntityId: 'entity-id', entityCode: 'EDU',
  nameEn: 'Education Department', nameAr: 'مديرية التربية', status: 'Active',
}
const supplier = {
  membershipId: 'supplier-membership', supplierId: 'supplier-id', supplierCode: 'ABC',
  legalName: 'Atlas Supplies', legalNameAr: 'أطلس للتوريدات', status: 'Active',
}
const copy = {
  en: {
    home: 'Welcome', create: 'Create tender', browse: 'Browse published tenders', audit: 'View audit log',
    choose: 'Choose organization', pending: 'No organization selected', platform: 'Platform scope',
    current: 'Current organization', switchEntity: 'Use this entity', switchSupplier: 'Use this supplier', direction: 'ltr',
  },
  ar: {
    home: 'مرحباً', create: 'إنشاء مناقصة', browse: 'تصفح المناقصات المنشورة', audit: 'عرض سجل التدقيق',
    choose: 'اختيار جهة العمل', pending: 'لم تُحدَّد جهة عمل', platform: 'نطاق المنصة',
    current: 'جهة العمل الحالية', switchEntity: 'استخدم هذه الجهة', switchSupplier: 'استخدم هذا المورد', direction: 'rtl',
  },
}

function renderHome(initialWorkspace: Workspace) {
  window.history.replaceState({}, '', '/')
  let workspace = initialWorkspace
  const switchRequests: { path: string; body: unknown }[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const path = new URL(input.toString(), 'http://localhost').pathname
    const context = {
      activeGovernmentEntityId: workspace === 'entity' ? entity.governmentEntityId : null,
      supplierOrganizationId: workspace === 'supplier' ? supplier.supplierId : null,
    }
    if (path === '/api/auth/refresh') return Response.json({ accessToken: 'token', csrfToken: 'csrf' })
    if (path === '/api/auth/me') return Response.json({ ...context, email: 'staff@example.test', id: 'user' })
    if (path === '/api/me/capabilities') {
      const permissions: string[] = [Permissions.platformAuditRead]
      if (workspace === 'entity') permissions.push(Permissions.entityTendersCreate)
      if (workspace === 'supplier') permissions.push(Permissions.supplierTendersViewPublished)
      return Response.json({ ...context, permissions })
    }
    if (path === '/api/auth/me/entity-memberships') return Response.json(workspace === 'platform' ? [] : [entity])
    if (path === '/api/auth/me/supplier-memberships') return Response.json(workspace === 'platform' ? [] : [supplier])
    if (init?.method === 'POST' && (path === '/api/auth/context/entity' || path === '/api/auth/context/supplier')) {
      switchRequests.push({ path, body: JSON.parse(String(init.body)) })
      workspace = path.endsWith('/entity') ? 'entity' : 'supplier'
      return Response.json({ accessToken: 'new-token' })
    }
    return new Response(null, { status: 404 })
  }))
  render(<I18nextProvider i18n={i18n}><AuthProvider><App /></AuthProvider></I18nextProvider>)
  return switchRequests
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  localStorage.clear()
})

describe.each(['en', 'ar'] as const)('organization workspace in %s', (locale) => {
  const labels = copy[locale]
  const entityName = locale === 'en' ? entity.nameEn : entity.nameAr
  const supplierName = locale === 'en' ? supplier.legalName : supplier.legalNameAr

  it('uses the selected organization and refreshed permissions when switching in either direction', async () => {
    await changeAppLocale(locale)
    const user = userEvent.setup()
    const requests = renderHome('entity')
    const main = within(await screen.findByRole('main'))
    expect(main.getByRole('heading', { name: entityName })).toBeVisible()
    expect(main.getByRole('link', { name: labels.create })).toHaveAttribute('href', '/entity/tenders/new')
    expect(main.queryByRole('link', { name: labels.browse })).not.toBeInTheDocument()

    const badge = within(screen.getByRole('banner')).getByRole('link', { name: new RegExp(entityName) })
    expect(badge).toHaveAttribute('href', '/context')
    badge.focus()
    await user.keyboard('{Enter}')
    expect(main.getByRole('heading', { name: labels.choose })).toHaveFocus()
    const currentEntity = main.getByText(labels.current).closest('li')!
    expect(currentEntity).toHaveAttribute('aria-current', 'true')
    expect(currentEntity).toHaveTextContent(entityName)
    expect(within(currentEntity).queryByRole('button')).not.toBeInTheDocument()
    await user.click(main.getByRole('button', { name: `${labels.switchSupplier}: ${supplierName}` }))

    expect(await main.findByRole('heading', { name: supplierName })).toBeVisible()
    expect(main.getByRole('heading', { name: labels.home })).toHaveFocus()
    expect(main.getByRole('link', { name: labels.browse })).toHaveAttribute('href', '/supplier/tenders')
    expect(main.queryByRole('link', { name: labels.create })).not.toBeInTheDocument()
    expect(main.getByRole('link', { name: labels.audit })).toHaveAttribute('href', '/platform/audit')

    await user.click(within(screen.getByRole('banner')).getByRole('link', { name: new RegExp(supplierName) }))
    const currentSupplier = main.getByText(labels.current).closest('li')!
    expect(currentSupplier).toHaveAttribute('aria-current', 'true')
    expect(currentSupplier).toHaveTextContent(supplierName)
    await user.click(main.getByRole('button', { name: `${labels.switchEntity}: ${entityName}` }))
    expect(await main.findByRole('link', { name: labels.create })).toBeVisible()
    expect(main.queryByRole('link', { name: labels.browse })).not.toBeInTheDocument()
    expect(requests).toEqual([
      { path: '/api/auth/context/supplier', body: { supplierId: supplier.supplierId } },
      { path: '/api/auth/context/entity', body: { governmentEntityId: entity.governmentEntityId } },
    ])
    expect(document.documentElement.dir).toBe(labels.direction)
  })

  it('shows a platform action for a user without organization memberships', async () => {
    await changeAppLocale(locale)
    renderHome('platform')
    const main = within(await screen.findByRole('main'))
    expect(main.getByRole('heading', { name: labels.platform })).toBeVisible()
    expect(main.getByRole('link', { name: labels.audit })).toHaveAttribute('href', '/platform/audit')
    expect(main.queryByRole('link', { name: labels.choose })).not.toBeInTheDocument()
    expect(main.queryByRole('link', { name: labels.create })).not.toBeInTheDocument()
    expect(main.queryByRole('link', { name: labels.browse })).not.toBeInTheDocument()
  })

  it('prioritizes the picker while keeping permitted platform actions', async () => {
    await changeAppLocale(locale)
    const user = userEvent.setup()
    renderHome('pending')
    const main = within(await screen.findByRole('main'))
    expect(main.getByRole('heading', { name: labels.pending })).toBeVisible()
    const choose = main.getByRole('link', { name: labels.choose })
    expect(choose).toHaveClass('btn--primary')
    expect(main.getByRole('link', { name: labels.audit })).toHaveAttribute('href', '/platform/audit')
    expect(main.queryByRole('link', { name: labels.create })).not.toBeInTheDocument()
    expect(main.queryByRole('link', { name: labels.browse })).not.toBeInTheDocument()
    await user.click(choose)
    expect(main.queryByText(labels.current)).not.toBeInTheDocument()
    await user.click(main.getByRole('button', { name: `${labels.switchEntity}: ${entityName}` }))
    expect(await main.findByRole('heading', { name: entityName })).toBeVisible()
    expect(main.getByRole('link', { name: labels.create })).toBeVisible()
  })
})

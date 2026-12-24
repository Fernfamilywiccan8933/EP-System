import { cleanup, screen, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { Permissions } from '../api/permissions'
import { changeAppLocale } from '../i18n/i18n'
import { renderTestApp } from '../test/renderTestApp'

type Workspace = 'entity' | 'supplier' | 'platform'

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
    home: 'Operations overview', create: 'Create tender', browse: 'Browse published tenders', audit: 'View audit log',
    choose: 'Choose organization', pending: 'No organization selected', platform: 'Platform scope',
    direction: 'ltr',
  },
  ar: {
    home: 'نظرة عامة على العمليات', create: 'إنشاء مناقصة', browse: 'تصفح المناقصات المنشورة', audit: 'عرض سجل التدقيق',
    choose: 'اختيار جهة العمل', pending: 'لم تُحدَّد جهة عمل', platform: 'نطاق المنصة',
    direction: 'rtl',
  },
}

function renderHome(initialWorkspace: Workspace) {
  window.history.replaceState({}, '', '/')
  const workspace = initialWorkspace
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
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
    if (path === '/api/auth/me/entity-memberships') return Response.json(workspace === 'entity' ? [entity] : [])
    if (path === '/api/auth/me/supplier-memberships') return Response.json(workspace === 'supplier' ? [supplier] : [])
    if (path.endsWith('/tenders')) return Response.json({
      hasNextPage: false,
      items: [{
        id: 'record', titles: [{ language: 'en', title: 'School supplies' }],
        submissionDeadlineUtc: '2099-01-01T00:00:00Z',
        ...(workspace === 'entity' ? { status: 'Draft' } : { entityNameEn: entity.nameEn, entityNameAr: entity.nameAr }),
      }],
    })
    if (path.endsWith('/audit-logs')) return Response.json({ items: [{
      id: 'event', occurredAtUtc: '2026-01-01T12:00:00Z', action: 'platform.entity.created', resourceType: 'Entity',
    }] })
    return new Response(null, { status: 404 })
  }))
  renderTestApp()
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

  it('scopes the register and metrics to the active workspace', async () => {
    await changeAppLocale(locale)
    renderHome('entity')
    const main = within(await screen.findByRole('main'))
    const record = await main.findByRole('link', { name: 'School supplies' })
    expect(record).toHaveAttribute('href', '/entity/tenders/record')
    expect(await main.findByText(locale === 'ar' ? 'إنشاء جهة حكومية' : 'Entity created')).toBeVisible()
    const drafts = main.getByRole('link', { name: locale === 'ar' ? /مسودة/ : /Draft/ })
    expect(drafts).toHaveAttribute('href', '/entity/tenders?status=Draft')
    expect(drafts).toHaveTextContent(new Intl.NumberFormat(locale, { minimumIntegerDigits: 2 }).format(1))
  })

  it.each(['entity', 'supplier'] as const)('shows the assigned %s and its actions without a picker', async (workspace) => {
    await changeAppLocale(locale)
    renderHome(workspace)
    const main = within(await screen.findByRole('main'))
    const isEntity = workspace === 'entity'
    const name = isEntity ? entityName : supplierName
    expect(main.getByRole('heading', { name })).toBeVisible()
    expect(main.getByRole('link', { name: isEntity ? labels.create : labels.browse })).toBeVisible()
    expect(main.queryByRole('link', { name: isEntity ? labels.browse : labels.create })).not.toBeInTheDocument()
    const banner = within(screen.getByRole('banner'))
    expect(banner.getByText(new RegExp(name))).toBeVisible()
    expect(banner.queryByRole('link', { name: new RegExp(name) })).not.toBeInTheDocument()
    expect(document.querySelector('a[href="/context"]')).toBeNull()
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

})

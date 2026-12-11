import { cleanup, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { I18nextProvider } from 'react-i18next'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import App from '../../App'
import { Permissions } from '../../api/permissions'
import type { EntityTender, SupplierTender, TenderDraftRequest } from '../../api/tenderApi'
import { AuthProvider } from '../../auth/AuthContext'
import i18n, { changeAppLocale } from '../../i18n/i18n'

const entityId = '41d6d88b-3785-49f7-a790-3f653f33a855'
const tenderId = '57eb70fb-c1a8-4352-8640-45c094ef03ca'
const supplierId = '81438d39-a7af-4688-92f4-90a25d33c5aa'
const entityApi = `/api/entities/${entityId}/tenders`
const supplierApi = `/api/supplier/organizations/${supplierId}/tenders`

function renderApp(path: string, supplier: boolean, api: (path: string, init?: RequestInit) => Response) {
  window.history.replaceState({}, '', path)
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = new URL(input.toString(), 'http://localhost')
    if (url.pathname === '/api/auth/refresh') {
      return Response.json({ accessToken: 'test-token', csrfToken: 'test-csrf' })
    }
    const context = { activeGovernmentEntityId: supplier ? null : entityId, supplierOrganizationId: supplier ? supplierId : null }
    if (url.pathname === '/api/auth/me') {
      return Response.json({ ...context, email: 'test@example.test', id: 'user' })
    }
    if (url.pathname === '/api/me/capabilities') {
      return Response.json({ ...context, permissions: supplier ? [Permissions.supplierTendersViewPublished]
        : [Permissions.entityTendersCreate, Permissions.entityTendersPublish] })
    }
    if (url.pathname.startsWith('/api/auth/me/')) return Response.json([])
    return api(url.pathname, init)
  }))
  return render(<I18nextProvider i18n={i18n}><AuthProvider><App /></AuthProvider></I18nextProvider>)
}

beforeEach(async () => {
  await changeAppLocale('en')
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  localStorage.clear()
})

it('creates, edits and publishes a bilingual tender through the staff screens', async () => {
  const user = userEvent.setup()
  const writes: { method: string; body?: TenderDraftRequest }[] = []
  let tender: EntityTender = {
    id: tenderId, governmentEntityId: entityId, status: 'Draft', submissionDeadlineUtc: '',
    publishedAtUtc: null, translations: [], canEdit: true,
  }

  renderApp('/entity/tenders', false, (path, init) => {
    const method = init?.method ?? 'GET'
    if (path === entityApi && method === 'GET') return Response.json({ items: [], hasNextPage: false })
    if (path === `${entityApi}/${tenderId}` && method === 'GET') return Response.json(tender)
    if ((path === entityApi && method === 'POST') || (path === `${entityApi}/${tenderId}` && method === 'PATCH')) {
      const body = JSON.parse(String(init?.body)) as TenderDraftRequest
      writes.push({ method, body })
      tender = { ...tender, submissionDeadlineUtc: body.submissionDeadlineUtc ?? tender.submissionDeadlineUtc,
        translations: [...tender.translations, ...(body.translations ?? [])] }
      return Response.json(tender, { status: method === 'POST' ? 201 : 200 })
    }
    if (path === `${entityApi}/${tenderId}/publish` && method === 'POST') {
      writes.push({ method })
      tender = { ...tender, status: 'Published', canEdit: false, publishedAtUtc: new Date().toISOString() }
      return Response.json(tender)
    }
    return new Response(null, { status: 404 })
  })

  await user.click(await screen.findByRole('link', { name: 'Create tender' }))
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Choose a valid submission deadline')
  await user.type(screen.getByLabelText('Title (English)'), 'School equipment')
  await user.type(screen.getByLabelText('Description (English)'), 'Supply tables')
  await user.click(screen.getByRole('button', { name: 'In 2 hours' }))
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(await screen.findByText('Add English and Arabic content before publishing.')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Publish tender' })).not.toBeInTheDocument()
  await user.click(screen.getByRole('link', { name: 'Edit draft' }))
  await screen.findByLabelText('Title (English)')

  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  const arabicTitle = screen.getByLabelText('العنوان (بالعربية)')
  expect(arabicTitle).toHaveAttribute('dir', 'rtl')
  expect(screen.getByLabelText('العنوان (بالإنجليزية)')).toHaveValue('School equipment')
  await user.type(arabicTitle, 'معدات مدرسية')
  await user.type(screen.getByLabelText('الوصف (بالعربية)'), 'توريد طاولات')
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))

  await user.click(await screen.findByRole('button', { name: 'نشر المناقصة' }))
  expect(await screen.findByText('تم نشر المناقصة.')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'تعديل المسودة' })).not.toBeInTheDocument()
  expect(writes[0].body?.submissionDeadlineUtc).toMatch(/Z$/)
  expect(writes.map((write) => write.method)).toEqual(['POST', 'PATCH', 'POST'])
  expect(writes[1].body).toEqual({ translations: [{ language: 'ar', title: 'معدات مدرسية', description: 'توريد طاولات' }] })
})

it('browses eligible supplier tenders and switches published content between English and Arabic', async () => {
  const user = userEvent.setup()
  const tender: SupplierTender = {
    id: tenderId, entityNameEn: 'Education Department', entityNameAr: 'مديرية التربية',
    submissionDeadlineUtc: new Date(Date.now() + 7_200_000).toISOString(), publishedAtUtc: new Date().toISOString(),
    translations: [{ language: 'en', title: 'School equipment', description: 'Supply tables' },
      { language: 'ar', title: 'معدات مدرسية', description: 'توريد طاولات' }],
  }
  renderApp('/supplier/tenders', true, (path) => {
    if (path === supplierApi) return Response.json({ items: [{ ...tender, titles: tender.translations }], hasNextPage: false })
    if (path === `${supplierApi}/${tenderId}`) return Response.json(tender)
    return new Response(null, { status: 404 })
  })

  await user.click(await screen.findByRole('link', { name: 'School equipment' }))
  expect(await screen.findByText('Supply tables')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Create tender' })).not.toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  const main = within(screen.getByRole('main'))
  expect(main.getByRole('heading', { level: 1, name: 'معدات مدرسية' })).toHaveAttribute('lang', 'ar')
  expect(main.getByText('توريد طاولات')).toBeInTheDocument()
  expect(main.getByText('مديرية التربية')).toBeInTheDocument()
})

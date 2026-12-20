import { cleanup, fireEvent, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { Permissions } from '../api/permissions'
import type { CrossEntityGrantResponse, EntityMembershipResponse, GovernmentEntityResponse } from '../api/types'
import { changeAppLocale } from '../i18n/i18n'
import { renderTestApp } from '../test/renderTestApp'

const entityId = '41d6d88b-3785-49f7-a790-3f653f33a855'
const otherEntityId = '57eb70fb-c1a8-4352-8640-45c094ef03ca'
const targetEntityId = '81438d39-a7af-4688-92f4-90a25d33c5aa'
const membershipPath = `/api/entities/${entityId}/memberships`
const grantsPath = '/api/platform/cross-entity-grants'
const entitiesPath = '/api/platform/entities'
const time = '2026-12-01T12:00:00Z'

const members: EntityMembershipResponse[] = [
  { id: 'alice', userId: 'a', email: 'alice@example.test', status: 'Active', roles: ['ProcurementOfficer'], createdAtUtc: time },
  { id: 'bob', userId: 'b', email: 'bob@example.test', status: 'Active', roles: ['FinancialReviewer'], createdAtUtc: time },
]

const entities: GovernmentEntityResponse[] = [
  { id: entityId, code: 'EDU', nameEn: 'Education Department', nameAr: 'مديرية التربية', status: 'Active', createdAtUtc: time, updatedAtUtc: null },
  { id: otherEntityId, code: 'HEA', nameEn: 'Health Department', nameAr: 'مديرية الصحة', status: 'Active', createdAtUtc: time, updatedAtUtc: null },
  { id: targetEntityId, code: 'TRA', nameEn: 'Transport Department', nameAr: 'مديرية النقل', status: 'Active', createdAtUtc: time, updatedAtUtc: null },
]

const grants: CrossEntityGrantResponse[] = [
  { id: 'education-health', sourceGovernmentEntityId: entityId, targetGovernmentEntityId: otherEntityId,
    scope: 'OperationalReport', expiresAtUtc: null, createdByUserId: 'user', createdAtUtc: time },
  { id: 'health-transport', sourceGovernmentEntityId: otherEntityId, targetGovernmentEntityId: targetEntityId,
    scope: 'OperationalReport', expiresAtUtc: null, createdByUserId: 'user', createdAtUtc: time },
]

function deferredResponse() {
  let resolve!: (response: Response) => void
  const response = new Promise<Response>((settle) => { resolve = settle })
  return { response, resolve }
}

type Write = { method: string; path: string; body?: unknown }

function renderAdmin(path: string, write: (request: Write) => Promise<Response> | Response, entityRows = entities) {
  window.history.replaceState({}, '', path)
  const writes: Write[] = []
  const reads: string[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const { pathname, searchParams } = new URL(input.toString(), 'http://localhost')
    const context = { activeGovernmentEntityId: path.startsWith('/entity/') ? entityId : null, supplierOrganizationId: null }
    if (pathname === '/api/auth/refresh') return Response.json({ accessToken: 'token', csrfToken: 'csrf' })
    if (pathname === '/api/auth/me') return Response.json({ ...context, email: 'admin@example.test', id: 'user' })
    if (pathname === '/api/me/capabilities') {
      return Response.json({ ...context, permissions: [Permissions.entityUsersManage, Permissions.platformEntitiesSuspend, Permissions.platformCrossEntityGrantManage] })
    }
    if (pathname.startsWith('/api/auth/me/')) return Response.json([])

    const method = init?.method ?? 'GET'
    if (method === 'GET') {
      reads.push(pathname)
      if (pathname === membershipPath) return Response.json(members)
      if (pathname === grantsPath) return Response.json(grants)
      if (pathname === entitiesPath) return Response.json(entities)
      if (pathname === `${entitiesPath}/page`) {
        const search = searchParams.get('search')?.toLowerCase() ?? ''
        const rows = entityRows.filter((entity) => [entity.code, entity.nameEn, entity.nameAr]
          .some((text) => text.toLowerCase().includes(search)))
        const offset = (Number(searchParams.get('page')) - 1) * 50
        return Response.json({ items: rows.slice(offset, offset + 50), hasNextPage: rows.length > offset + 50 })
      }
      return new Response(null, { status: 404 })
    }

    const request = { method, path: pathname, body: init?.body ? JSON.parse(String(init.body)) as unknown : undefined }
    writes.push(request)
    return write(request)
  }))
  renderTestApp()
  return { writes, reads }
}

beforeEach(async () => { await changeAppLocale('en') })

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('edits roles explicitly, cancels by keyboard, and keeps the selections through failure and a language switch', async () => {
  const user = userEvent.setup()
  const first = deferredResponse()
  let attempts = 0
  const { writes, reads } = renderAdmin('/entity/memberships', () => ++attempts === 1 ? first.response
    : Response.json({ ...members[0], roles: ['TenderCreator'] }))

  const row = await screen.findByRole('row', { name: /alice@example.test/ })
  const trigger = within(row).getByRole('button', { name: 'Edit roles' })
  trigger.focus()
  await user.keyboard('{Enter}')
  let panel = screen.getByRole('form', { name: 'Edit roles' })
  expect(within(panel).getByRole('heading')).toHaveFocus()
  expect(within(panel).getByText('alice@example.test')).toBeInTheDocument()
  await user.tab()
  expect(within(panel).getByRole('checkbox', { name: 'Entity administrator' })).toHaveFocus()
  const changeRoles = async (editor: HTMLElement) => {
    const officer = within(editor).getByRole('checkbox', { name: 'Procurement officer' })
    officer.focus()
    await user.keyboard(' ')
    await user.click(within(editor).getByRole('checkbox', { name: 'Tender creator' }))
  }
  await changeRoles(panel)
  expect(writes).toEqual([])
  expect(within(row).getByText('Procurement officer')).toBeInTheDocument()
  await user.keyboard('{Escape}')
  expect(screen.queryByRole('form', { name: 'Edit roles' })).not.toBeInTheDocument()
  expect(trigger).toHaveFocus()
  expect(writes).toEqual([])

  await user.click(trigger)
  panel = screen.getByRole('form', { name: 'Edit roles' })
  expect(within(panel).getByRole('checkbox', { name: 'Procurement officer' })).toBeChecked()
  expect(within(panel).getByRole('checkbox', { name: 'Tender creator' })).not.toBeChecked()
  await changeRoles(panel)
  const save = within(panel).getByRole('button', { name: 'Save changes' })
  await user.click(save)
  expect(save).toHaveAttribute('aria-disabled', 'true')
  expect(within(panel).getByRole('status')).toHaveTextContent('Applying changes')
  expect(within(row).getByText('Procurement officer')).toBeInTheDocument()
  fireEvent.submit(panel)
  expect(writes).toEqual([{ method: 'PUT', path: `${membershipPath}/alice/roles`, body: { roles: ['TenderCreator'] } }])

  first.resolve(new Response(null, { status: 503 }))
  expect(await within(panel).findByRole('alert')).toHaveTextContent('Could not update roles')
  expect(within(panel).getByRole('checkbox', { name: 'Tender creator' })).toBeChecked()
  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  expect(within(panel).getByRole('checkbox', { name: 'منشئ المناقصات' })).toBeChecked()
  expect(within(panel).getByRole('checkbox', { name: 'مسؤول المشتريات' })).not.toBeChecked()
  await user.click(within(panel).getByRole('button', { name: 'حفظ التغييرات' }))
  expect(await screen.findByText('تم حفظ أدوار العضوية.')).toHaveAttribute('role', 'status')
  expect(within(row).getByText('منشئ المناقصات')).toBeInTheDocument()
  expect(within(screen.getByRole('row', { name: /bob@example.test/ })).getByText('مراجع مالي')).toBeInTheDocument()
  expect(trigger).toHaveFocus()
  expect(writes).toHaveLength(2)
  expect(writes[0]).toEqual(writes[1])
  expect(reads).toEqual([membershipPath])
})

it.each([
  {
    name: 'membership revocation', locale: 'ar' as const, path: '/entity/memberships',
    rowName: /bob@example.test/, otherRowName: /alice@example.test/, actionLabel: 'إلغاء العضوية', cancelLabel: 'إلغاء',
    heading: 'هل تريد إلغاء هذه العضوية؟', details: ['bob@example.test'],
    request: { method: 'DELETE', path: `${membershipPath}/bob`, body: undefined },
    success: 'تم إلغاء العضوية.', failure: 'تعذر إلغاء العضوية.', before: 'نشطة', after: 'ملغاة',
    response: () => new Response(null, { status: 204 }),
  },
  {
    name: 'government entity suspension', locale: 'en' as const, path: '/platform/entities',
    rowName: /Health Department/, otherRowName: /Education Department/, actionLabel: 'Suspend entity', cancelLabel: 'Cancel',
    heading: 'Suspend this government entity?', details: ['Health Department', 'HEA'],
    request: { method: 'PATCH', path: `${entitiesPath}/${otherEntityId}`, body: { status: 'Suspended' } },
    success: 'Government entity suspended.', failure: 'Could not suspend entity.', before: 'Active', after: 'Suspended',
    response: () => Response.json({ ...entities[1], status: 'Suspended' }),
  },
  {
    name: 'government entity reactivation', locale: 'ar' as const, path: '/platform/entities',
    rowName: /مديرية الصحة/, otherRowName: /مديرية التربية/, actionLabel: 'إعادة تفعيل الجهة', cancelLabel: 'إلغاء',
    heading: 'هل تريد إعادة تفعيل هذه الجهة الحكومية؟', details: ['مديرية الصحة', 'HEA'],
    request: { method: 'PATCH', path: `${entitiesPath}/${otherEntityId}`, body: { status: 'Active' } },
    success: 'تمت إعادة تفعيل الجهة الحكومية.', failure: 'تعذرت إعادة تفعيل الجهة.', before: 'معلّقة', after: 'نشطة',
    entityRows: entities.map(entity => entity.id === otherEntityId ? { ...entity, status: 'Suspended' } : entity),
    response: () => Response.json(entities[1]),
  },
  {
    name: 'cross-entity grant revocation', locale: 'ar' as const, path: '/platform/grants',
    rowName: /مديرية التربية/, otherRowName: /مديرية النقل/, actionLabel: 'إلغاء التفويض', cancelLabel: 'إلغاء',
    heading: 'هل تريد إلغاء هذا التفويض بين الجهات؟', details: ['EDU (مديرية التربية)', 'HEA (مديرية الصحة)', 'تقرير تشغيلي'],
    request: { method: 'DELETE', path: `${grantsPath}/education-health`, body: undefined },
    success: 'تم إلغاء التفويض بين الجهات.', failure: 'تعذر إلغاء التفويض.', before: 'تقرير تشغيلي', after: null,
    response: () => new Response(null, { status: 204 }),
  },
])('confirms $name, updates only the affected row, and allows retry', async (scenario) => {
  await changeAppLocale(scenario.locale)
  const user = userEvent.setup()
  const first = deferredResponse()
  let attempts = 0
  const { writes } = renderAdmin(scenario.path, () => ++attempts === 1 ? first.response : scenario.response(), scenario.entityRows)
  const row = await screen.findByRole('row', { name: scenario.rowName })
  const otherRow = screen.getByRole('row', { name: scenario.otherRowName })
  const original = otherRow.textContent
  const trigger = within(row).getByRole('button', { name: scenario.actionLabel })
  await user.click(trigger)

  let panel = screen.getByRole('form', { name: scenario.heading })
  for (const detail of scenario.details) expect(within(panel).getByText(detail)).toBeInTheDocument()
  expect(within(panel).getByRole('heading')).toHaveFocus()
  await user.click(within(panel).getByRole('button', { name: scenario.cancelLabel }))
  expect(trigger).toHaveFocus()
  expect(writes).toEqual([])

  await user.keyboard('{Enter}')
  panel = screen.getByRole('form', { name: scenario.heading })
  await user.tab()
  const confirm = within(panel).getByRole('button', { name: scenario.actionLabel })
  expect(confirm).toHaveFocus()
  await user.keyboard('{Enter}')
  expect(confirm).toHaveAttribute('aria-disabled', 'true')
  expect(within(panel).getByRole('button', { name: scenario.cancelLabel })).toBeDisabled()
  expect(within(row).getByText(scenario.before)).toBeInTheDocument()
  await user.keyboard('{Enter}{Escape}')
  expect(writes).toEqual([scenario.request])
  expect(panel).toBeInTheDocument()

  first.resolve(new Response(null, { status: 503 }))
  expect(await within(panel).findByRole('alert')).toHaveTextContent(scenario.failure)
  expect(within(row).getByText(scenario.before)).toBeInTheDocument()
  await user.click(confirm)
  expect(await screen.findByText(scenario.success)).toHaveAttribute('role', 'status')
  expect(writes).toEqual([scenario.request, scenario.request])
  if (scenario.after) expect(within(row).getByText(scenario.after)).toBeInTheDocument()
  else expect(row).not.toBeInTheDocument()
  expect(otherRow).toBeInTheDocument()
  expect(otherRow.textContent).toBe(original)
  expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
})

it('reaches an entity beyond fifty rows, resets to page one on Arabic-name search, and suspends the result', async () => {
  const user = userEvent.setup()
  const target = { ...entities[1], nameAr: 'مديرية مميزة' }
  const rows = Array.from({ length: 50 }, (_, index) => ({
    ...entities[0], id: `extra-${index}`, code: `CODE-${index}`,
  })).concat(target)
  const { writes } = renderAdmin('/platform/entities',
    () => Response.json({ ...target, status: 'Suspended' }), rows)
  await screen.findByText('CODE-49')
  expect(screen.queryByText(target.nameEn)).not.toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Next' }))
  expect(await screen.findByText(target.nameEn)).toBeVisible()
  expect(screen.getByText('Page 2')).toBeVisible()

  const search = screen.getByRole('searchbox', { name: 'Search by entity code or name' })
  fireEvent.change(search, { target: { value: target.nameAr } })
  expect(await screen.findByText(target.nameEn)).toBeVisible()
  expect(screen.getByText('Page 1')).toBeVisible()
  const row = screen.getByRole('row', { name: /Health Department/ })
  await user.click(within(row).getByRole('button', { name: 'Suspend entity' }))
  const confirmation = screen.getByRole('form', { name: 'Suspend this government entity?' })
  await user.click(within(confirmation).getByRole('button', { name: 'Suspend entity' }))
  expect(await within(row).findByText('Suspended')).toBeVisible()
  expect(writes).toEqual([{ method: 'PATCH', path: `${entitiesPath}/${target.id}`, body: { status: 'Suspended' } }])
})

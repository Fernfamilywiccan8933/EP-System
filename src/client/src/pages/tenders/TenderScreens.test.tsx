import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { Permissions } from '../../api/permissions'
import type { EntityTender, SupplierTender, TenderDraftRequest } from '../../api/tenderApi'
import { changeAppLocale } from '../../i18n/i18n'
import { renderTestApp } from '../../test/renderTestApp'

const entityId = '41d6d88b-3785-49f7-a790-3f653f33a855'
const tenderId = '57eb70fb-c1a8-4352-8640-45c094ef03ca'
const supplierId = '81438d39-a7af-4688-92f4-90a25d33c5aa'
const entityApi = `/api/entities/${entityId}/tenders`
const supplierApi = `/api/supplier/organizations/${supplierId}/tenders`

function renderApp(path: string, supplier: boolean, api: (path: string, init: RequestInit | undefined, query: URLSearchParams) => Response) {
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
    if (url.pathname === '/api/auth/me/entity-memberships' && !supplier) {
      return Response.json([{ membershipId: 'membership', governmentEntityId: entityId, entityCode: 'EDU',
        nameEn: 'Education Department', nameAr: 'مديرية التربية', status: 'Active' }])
    }
    if (url.pathname.startsWith('/api/auth/me/')) return Response.json([])
    return api(url.pathname, init, url.searchParams)
  }))
  return renderTestApp()
}

beforeEach(async () => {
  await changeAppLocale('en')
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  localStorage.clear()
})

it('requests advisory notes for a released envelope and supports a localized retry', async () => {
  const user = userEvent.setup()
  const deadline = '2026-01-01T13:00:00Z'
  const record = `${entityApi}/${tenderId}`
  const requests: string[] = []
  renderApp(`/entity/tenders/${tenderId}`, false, (path, init) => {
    if (path === record) return Response.json({
      id: tenderId, governmentEntityId: entityId, status: 'Published', submissionDeadlineUtc: deadline,
      publishedAtUtc: deadline, canEdit: false, translations: [],
    })
    if (path === `${record}/opening`) return Response.json({
      technicalOpenedAtUtc: deadline, financialOpenedAtUtc: null, canReviewTechnical: true, canReviewFinancial: false,
      technicalPassingScore: 70,
    })
    if (path === `${record}/opening/technical/bids`) return Response.json({
      items: [{ id: 'bid', submittedAtUtc: deadline, hasTechnicalDocument: true, evaluation: null }], hasNextPage: false,
    })
    if (path === `${record}/opening/technical/bids/bid/advisory` && init?.method === 'POST') {
      requests.push(new Headers(init.headers).get('Accept-Language') ?? '')
      return requests.length === 1 ? Response.json({ title: 'AI advisory is unavailable.' }, { status: 503 })
        : Response.json({ summary: 'ملاحظات للمراجعة', reviewPoints: ['تحقّق من الكميات'], model: 'stub' })
    }
    return new Response(null, { status: 404 })
  })

  const region = within(await screen.findByRole('region', { name: 'AI advisory' }, { timeout: 5000 }))
  const button = region.getByRole('button', { name: 'Generate review notes' })
  expect(button).toHaveAccessibleDescription(expect.stringContaining('official scores'))
  expect(requests).toEqual([])
  button.focus()
  await user.keyboard('{Enter}')
  expect(await region.findByRole('alert')).toHaveTextContent('AI advisory is unavailable.')

  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement).toHaveAttribute('dir', 'rtl')
  await user.click(region.getByRole('button', { name: 'إنشاء ملاحظات المراجعة' }))
  const notes = await region.findByText('ملاحظات للمراجعة')
  expect(notes.parentElement).toHaveAttribute('lang', 'ar')
  expect(region.getByText('وضع تجريبي')).toBeInTheDocument()
  expect(requests).toEqual(['en', 'ar'])
})

it('shows advisory reasons and tender and bid sources without entering a compliance decision', async () => {
  const user = userEvent.setup()
  const deadline = '2026-01-01T13:00:00Z'
  const record = `${entityApi}/${tenderId}`
  const mutations: string[] = []
  renderApp(`/entity/tenders/${tenderId}`, false, (path, init) => {
    if (init?.method && init.method !== 'GET') mutations.push(path)
    if (path === record) return Response.json({
      id: tenderId, governmentEntityId: entityId, status: 'Published', submissionDeadlineUtc: deadline,
      publishedAtUtc: deadline, canEdit: false, translations: [],
    })
    if (path === `${record}/opening`) return Response.json({
      technicalOpenedAtUtc: deadline, financialOpenedAtUtc: null, canReviewTechnical: true, canReviewFinancial: false,
      technicalPassingScore: 70,
    })
    if (path === `${record}/opening/technical/bids`) return Response.json({
      items: [{ id: 'bid', submittedAtUtc: deadline, hasTechnicalDocument: true, evaluation: null }], hasNextPage: false,
    })
    if (path === `${record}/opening/technical/bids/bid/advisory`) return Response.json({
      model: 'local', reviewPoints: [], summary: null, comparison: {
        pagesRead: 1, pageCount: 3, partial: true, findings: [{
          requirement: { requirement: 'At least 36 months of warranty', page: 1, quote: 'Warranty minimum: 36 months.' },
          finding: { number: 1, status: 'possible_mismatch', reason: 'The bid offers 24 months, below the required 36.',
            page: 2, quote: 'Warranty offered: 24 months.' },
        }, {
          requirement: { requirement: 'Document the safety standard' },
          finding: { number: 2, status: 'not_found', reason: 'No supporting evidence was found in the sampled bid text.',
            page: null, quote: null },
        }],
      },
    })
    return new Response(null, { status: 404 })
  })

  const advisory = within(await screen.findByRole('region', { name: 'AI advisory' }, { timeout: 5000 }))
  await user.click(advisory.getByRole('button', { name: 'Generate review notes' }))
  const comparison = within(await advisory.findByRole('region', { name: 'Technical checklist comparison' }))
  expect(comparison.getByText('Possible mismatch')).toBeInTheDocument()
  expect(comparison.getByText('Tender PDF page 1')).toBeInTheDocument()
  expect(comparison.getByText('Bid PDF page 2')).toBeInTheDocument()
  expect(comparison.getByText('The bid offers 24 months, below the required 36.')).toBeInTheDocument()
  expect(comparison.getByText('Evidence not found in sampled text')).toBeInTheDocument()
  expect(comparison.getAllByText('Why it was flagged')).toHaveLength(2)
  expect(comparison.getByRole('status')).toHaveTextContent('1 of 3')
  expect(screen.getByLabelText('Technical score (0–100)')).toHaveValue('')

  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  expect(await comparison.findByText('تعارض محتمل')).toBeInTheDocument()
  expect(comparison.getAllByText('سبب الملاحظة')).toHaveLength(2)
  expect(mutations).toEqual([`${record}/opening/technical/bids/bid/advisory`])
})

it('uses 70 as the passing mark and saves the reviewer’s numeric score in both languages', async () => {
  const user = userEvent.setup()
  const deadline = '2026-01-01T13:00:00Z'
  const record = `${entityApi}/${tenderId}`
  const writes: { qualityScore: number; notes: string }[] = []
  renderApp(`/entity/tenders/${tenderId}`, false, (path, init) => {
    if (path === record) return Response.json({
      id: tenderId, governmentEntityId: entityId, status: 'Published', submissionDeadlineUtc: deadline,
      publishedAtUtc: deadline, canEdit: false, translations: [],
    })
    if (path === `${record}/opening`) return Response.json({
      technicalOpenedAtUtc: deadline, financialOpenedAtUtc: null, canReviewTechnical: true,
      canReviewFinancial: false, technicalPassingScore: 70,
    })
    if (path === `${record}/opening/technical/bids`) return Response.json({
      items: [{ id: 'bid', submittedAtUtc: deadline, hasTechnicalDocument: true, evaluation: null }], hasNextPage: false,
    })
    if (path === `${record}/opening/technical/bids/bid/evaluation` && init?.method === 'PUT') {
      const body = JSON.parse(String(init.body)) as typeof writes[number]
      writes.push(body)
      return Response.json({ ...body, passed: body.qualityScore >= 70 })
    }
    return new Response(null, { status: 404 })
  })

  const input = await screen.findByLabelText('Technical score (0–100)', {}, { timeout: 5000 })
  expect(screen.getByText('Enter a technical score from 0 to 100. A score of 70 or higher passes.')).toBeInTheDocument()
  const review = within(input.closest('form')!)
  await user.click(review.getByRole('button', { name: 'Save evaluation' }))
  expect(input).toHaveFocus()
  expect(input).toHaveAttribute('aria-invalid', 'true')
  expect(writes).toEqual([])

  fireEvent.change(input, { target: { value: '69.99' } })
  expect(review.getByRole('status')).toHaveTextContent('The financial envelope stays sealed.')
  await user.click(review.getByRole('button', { name: 'Save evaluation' }))
  await waitFor(() => expect(writes).toEqual([{ qualityScore: 69.99, notes: '' }]))

  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  fireEvent.change(input, { target: { value: '٧٠' } })
  expect(review.getByRole('status')).toHaveTextContent('تجتاز هذه الدرجة التقييم الفني.')
  await user.click(review.getByRole('button', { name: 'حفظ التقييم' }))
  await waitFor(() => expect(writes).toEqual([{ qualityScore: 69.99, notes: '' }, { qualityScore: 70, notes: '' }]))
})

it('appends only confirmed PDF items to a new tender with existing pricing rows', async () => {
  const user = userEvent.setup()
  const writes: TenderDraftRequest[] = []
  const record = `${entityApi}/${tenderId}`
  const display = () => Response.json({
    id: tenderId, governmentEntityId: entityId, status: 'Draft', submissionDeadlineUtc: writes[0]?.submissionDeadlineUtc,
    publishedAtUtc: null, canEdit: true, translations: writes[0]?.translations ?? [], requirements: writes[0]?.requirements,
  })
  renderApp('/entity/tenders/new', false, (path, init) => {
    if (path === `${entityApi}/items/extract` && init?.method === 'POST') return Response.json({
      model: 'local', pagesRead: 1, pageCount: 2, partial: true,
      suggestions: [
        { nameEn: 'Chairs', nameAr: null, quantity: '50', unitEn: null, unitAr: null, descriptionEn: null,
          descriptionAr: null, page: 1, quote: 'Supply 50 Chairs.', reason: 'The line requests 50 chairs.' },
        { nameEn: 'Shelves', nameAr: null, quantity: null, unitEn: null, unitAr: null, descriptionEn: null,
          descriptionAr: null, page: 1, quote: 'Shelves are also required.', reason: 'Shelves are listed for procurement.' },
      ],
    })
    if (path === entityApi && init?.method === 'POST') {
      writes.push(JSON.parse(String(init.body)) as TenderDraftRequest)
      return display()
    }
    if (path === record) return display()
    return new Response(null, { status: 404 })
  })

  await user.type(await screen.findByLabelText('Title (English)'), 'Classroom furniture')
  await user.type(screen.getByLabelText('Description (English)'), 'Supply furniture')
  await user.click(screen.getByRole('button', { name: 'In 2 hours' }))
  await user.type(screen.getByPlaceholderText('USD'), 'USD')
  await user.click(screen.getByRole('button', { name: 'Add item' }))
  const original = within(screen.getByRole('group', { name: 'Item 1' }))
  fireEvent.change(original.getByLabelText('Item name (English)'), { target: { value: 'Desks' } })
  fireEvent.change(original.getByLabelText('Item name (Arabic)'), { target: { value: 'طاولات' } })
  fireEvent.change(original.getByLabelText('Unit (English)'), { target: { value: 'each' } })
  fireEvent.change(original.getByLabelText('Unit (Arabic)'), { target: { value: 'قطعة' } })
  fireEvent.change(original.getByLabelText('Quantity'), { target: { value: '8' } })
  await user.upload(screen.getByLabelText('Supporting requirements PDF (optional)'),
    new File(['%PDF-1.7'], 'items.pdf', { type: 'application/pdf' }))
  await user.click(screen.getByRole('button', { name: 'Extract items from PDF' }))
  const preview = within(await screen.findByRole('group', { name: 'Suggested item 1' }))
  expect(preview.getByText('Supply 50 Chairs.')).toBeInTheDocument()
  expect(preview.getByText('The line requests 50 chairs.')).toBeInTheDocument()
  expect(preview.getByLabelText('Quantity')).toHaveValue(50)
  expect(preview.getByLabelText('Unit (English)')).toHaveValue('')
  expect(within(screen.getByRole('group', { name: 'Suggested item 2' })).getByLabelText('Quantity')).toHaveValue(null)
  expect(screen.queryByRole('group', { name: 'Item 2' })).not.toBeInTheDocument()
  await user.click(preview.getByRole('checkbox', { name: 'Add this item' }))
  await user.click(screen.getByRole('button', { name: 'Add selected items' }))
  expect(preview.getByLabelText('Item name (Arabic)')).toHaveFocus()
  expect(writes).toEqual([])
  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  fireEvent.change(preview.getByLabelText('اسم البند (العربية)'), { target: { value: 'كراسٍ' } })
  fireEvent.change(preview.getByLabelText('وحدة القياس (الإنجليزية)'), { target: { value: 'each' } })
  fireEvent.change(preview.getByLabelText('وحدة القياس (العربية)'), { target: { value: 'قطعة' } })
  await user.click(screen.getByRole('button', { name: 'إضافة البنود المحددة' }))
  expect(await screen.findByText('تمت إضافة بند إلى جدول التسعير.')).toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))
  await waitFor(() => expect(writes).toHaveLength(1))
  expect(writes[0].requirements?.items).toEqual([
    expect.objectContaining({ nameEn: 'Desks', quantity: 8, unitEn: 'each' }),
    expect.objectContaining({ nameEn: 'Chairs', nameAr: 'كراسٍ', quantity: 50, unitEn: 'each', unitAr: 'قطعة' }),
  ])
  expect(writes[0].requirements?.items[1]).not.toHaveProperty('unitPrice')
  expect(writes[0].requirementsPdf).toBeTruthy()
})

it('shows checklist evidence, requires confirmation, and saves the publisher’s edit', async () => {
  const user = userEvent.setup()
  const deadline = new Date(Date.now() + 7200000).toISOString()
  const record = `${entityApi}/${tenderId}`
  const tender: EntityTender = {
    id: tenderId, governmentEntityId: entityId, status: 'Draft', submissionDeadlineUtc: deadline,
    publishedAtUtc: null, canEdit: true, translations: [{ language: 'en', title: 'Equipment', description: 'Supply tables' }],
  }
  const writes: TenderDraftRequest[] = []
  renderApp(`/entity/tenders/${tenderId}/edit`, false, (path, init) => {
    if (path === record && init?.method === 'PATCH') {
      writes.push(JSON.parse(String(init.body)) as TenderDraftRequest)
      return Response.json({ ...tender, hasRequirementsPdf: true, technicalChecklist: writes[0].confirmTechnicalChecklist?.entries })
    }
    if (path === record) return Response.json(writes.length
      ? { ...tender, hasRequirementsPdf: true, technicalChecklist: writes[0].confirmTechnicalChecklist?.entries } : tender)
    if (path === `${entityApi}/technical-checklist/extract` && init?.method === 'POST') return Response.json({
      pdfVersion: 'version-one', model: 'local', pagesRead: 1, pageCount: 2, partial: true,
      suggestions: [{ requirement: 'Minimum warranty', page: 1, quote: 'Warranty: 24 months.', reason: 'The PDF sets a duration.' }],
    })
    return new Response(null, { status: 404 })
  })
  await user.upload(await screen.findByLabelText('Supporting requirements PDF (optional)'),
    new File(['%PDF-1.7'], 'requirements.pdf', { type: 'application/pdf' }))
  await user.click(screen.getByRole('button', { name: 'Extract from PDF' }))
  expect(await screen.findByText('The PDF sets a duration.')).toBeInTheDocument()
  expect(screen.getByText('Warranty: 24 months.')).toBeInTheDocument()
  expect(screen.getByText('PDF page 1')).toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Confirm the checklist')
  expect(writes).toEqual([])

  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  fireEvent.change(screen.getByLabelText('المتطلب 1'), { target: { value: 'Warranty of at least 24 months' } })
  await user.click(screen.getByRole('button', { name: 'تأكيد المتطلبات' }))
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))
  expect(await screen.findByText('Warranty of at least 24 months', { selector: 'li' })).toBeInTheDocument()
  expect(writes[0].confirmTechnicalChecklist).toEqual({
    pdfVersion: 'version-one',
    entries: [{ requirement: 'Warranty of at least 24 months', page: 1, quote: 'Warranty: 24 months.' }],
  })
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
        technicalWeight: body.technicalWeight ?? tender.technicalWeight,
        translations: [...tender.translations, ...(body.translations ?? [])] }
      return Response.json(tender, { status: method === 'POST' ? 201 : 200 })
    }
    if (path === `${entityApi}/${tenderId}/publish` && method === 'POST') {
      writes.push({ method, body: init?.body ? JSON.parse(String(init.body)) as TenderDraftRequest : undefined })
      tender = { ...tender, status: 'Published', canEdit: false, publishedAtUtc: new Date().toISOString() }
      return Response.json(tender)
    }
    return new Response(null, { status: 404 })
  })

  await user.click(await screen.findByRole('link', { name: 'Create tender' }))
  const readiness = within(screen.getByRole('region', { name: 'Draft readiness' }))
  expect(readiness.getAllByText('Needs attention')).toHaveLength(3)
  await user.click(readiness.getByRole('button', { name: 'Add English content' }))
  const englishTitle = screen.getByLabelText('Title (English)')
  expect(englishTitle).toHaveFocus()
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  await waitFor(() => expect(englishTitle).toHaveFocus())
  expect(englishTitle).toHaveAttribute('aria-invalid', 'true')
  expect(englishTitle).toHaveAccessibleDescription('Enter a title and description in at least one language.')
  const englishDeadline = screen.getByLabelText('Submission deadline')
  expect(englishDeadline).toHaveAttribute('aria-invalid', 'true')
  expect(englishDeadline).toHaveAccessibleDescription(expect.stringContaining('Choose a valid submission deadline'))
  expect(englishDeadline).toHaveAccessibleDescription(expect.stringContaining('Local time zone'))

  await user.type(englishTitle, 'School equipment')
  const englishDescription = screen.getByLabelText('Description (English)')
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  await waitFor(() => expect(englishDescription).toHaveFocus())
  expect(englishDescription).toHaveAccessibleDescription('Enter a description for this language.')
  await user.type(englishDescription, 'Supply tables')
  await user.click(screen.getByRole('button', { name: 'In 2 hours' }))
  expect(readiness.getAllByText('Ready')).toHaveLength(2)
  const technicalWeight = screen.getByLabelText('Technical weight (%)')
  const financialWeight = screen.getByLabelText('Financial weight (%)')
  expect(technicalWeight).toHaveValue('60')
  expect(financialWeight).toHaveValue('40')
  fireEvent.change(technicalWeight, { target: { value: '72.25' } })
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(technicalWeight).toHaveFocus()
  expect(financialWeight).toHaveAccessibleDescription(expect.stringContaining('must add up to 100%'))
  expect(writes).toHaveLength(0)
  fireEvent.change(financialWeight, { target: { value: '٢٧٫٧٥' } })
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(await screen.findByText('Add English and Arabic content before publishing.')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Publish tender' })).not.toBeInTheDocument()

  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  await user.click(screen.getByRole('link', { name: 'إضافة المحتوى بالعربية' }))
  const arabicTitle = await screen.findByLabelText('العنوان (بالعربية)')
  await waitFor(() => expect(arabicTitle).toHaveFocus())
  expect(arabicTitle).toHaveAttribute('dir', 'rtl')
  expect(screen.getByLabelText('العنوان (بالإنجليزية)')).toHaveValue('School equipment')
  expect(screen.getByLabelText('وزن التقييم المالي (%)')).toHaveValue('27.75')
  await user.type(arabicTitle, 'معدات مدرسية')
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))
  const arabicDescription = screen.getByLabelText('الوصف (بالعربية)')
  await waitFor(() => expect(arabicDescription).toHaveFocus())
  expect(arabicDescription).toHaveAttribute('aria-invalid', 'true')
  expect(arabicDescription).toHaveAccessibleDescription('أدخل وصفًا بهذه اللغة.')
  await user.type(arabicDescription, 'توريد طاولات')
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))

  const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone
  const review = await screen.findByRole('form', { name: 'مراجعة النشر' })
  expect(within(review).getByText('مديرية التربية')).toBeInTheDocument()
  expect(within(review).getByText(timeZone)).toBeInTheDocument()
  expect(review.querySelector('time')).toHaveAttribute('datetime', tender.submissionDeadlineUtc)
  expect(within(review).getByRole('button', { name: 'نشر المناقصة' })).toHaveAccessibleDescription(expect.stringContaining('يغلق المسودة أمام التعديل'))
  await user.click(screen.getByRole('button', { name: 'English' }))
  const englishReview = within(screen.getByRole('form', { name: 'Review publication' }))
  expect(englishReview.getByText('Active organization')).toBeInTheDocument()
  expect(englishReview.getByText('Education Department')).toBeInTheDocument()
  expect(englishReview.getByText('Technical 72.25% · Price 27.75%')).toBeInTheDocument()
  expect(englishReview.getByRole('button', { name: 'Publish tender' })).toHaveAccessibleDescription(expect.stringContaining('locks the draft for editing'))
  await user.click(screen.getByRole('button', { name: 'Arabic' }))

  const arabicReview = within(screen.getByRole('form', { name: 'مراجعة النشر' }))
  const arabicDeadline = arabicReview.getByLabelText('الموعد النهائي لتقديم العروض')
  fireEvent.change(arabicDeadline, { target: { value: '2000-01-01T09:00' } })
  await user.click(arabicReview.getByRole('button', { name: 'نشر المناقصة' }))
  await waitFor(() => expect(arabicDeadline).toHaveFocus())
  expect(arabicDeadline).toHaveAttribute('aria-invalid', 'true')
  expect(arabicDeadline).toHaveAccessibleDescription(expect.stringContaining('اختر موعدًا نهائيًا صالحًا'))
  expect(writes).toHaveLength(2)

  await user.click(arabicReview.getByRole('button', { name: 'بعد أربع ساعات' }))
  const confirmedDeadline = review.querySelector('time')?.dateTime
  expect(confirmedDeadline).toBeTruthy()
  expect(confirmedDeadline).not.toBe(tender.submissionDeadlineUtc)
  await user.click(arabicReview.getByRole('button', { name: 'نشر المناقصة' }))
  expect(await screen.findByText('تم نشر المناقصة.')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'تعديل المسودة' })).not.toBeInTheDocument()
  expect(writes[0].body?.submissionDeadlineUtc).toMatch(/Z$/)
  expect(writes[0].body?.technicalWeight).toBe(72.25)
  expect(writes.map((write) => write.method)).toEqual(['POST', 'PATCH', 'POST'])
  expect(writes[1].body).toEqual({ translations: [{ language: 'ar', title: 'معدات مدرسية', description: 'توريد طاولات' }] })
  expect(writes[2].body).toEqual({ submissionDeadlineUtc: confirmedDeadline })
})

it('associates API validation with the edited language and focuses that field', async () => {
  const user = userEvent.setup()
  await changeAppLocale('ar')
  const tender: EntityTender = {
    id: tenderId, governmentEntityId: entityId, status: 'Draft', submissionDeadlineUtc: new Date(Date.now() + 7_200_000).toISOString(),
    publishedAtUtc: null, translations: [{ language: 'en', title: 'Equipment', description: 'Supplies' }], canEdit: true,
  }
  renderApp(`/entity/tenders/${tenderId}/edit?language=ar`, false, (path, init) => {
    if (path === `${entityApi}/${tenderId}` && init?.method === 'GET') return Response.json(tender)
    return Response.json({ errors: { 'Translations[0].Title': ['Invalid title.'], SubmissionDeadlineUtc: ['Invalid deadline.'] } }, { status: 400 })
  })

  const title = await screen.findByLabelText('العنوان (بالعربية)')
  fireEvent.change(title, { target: { value: 'عنوان المناقصة' } })
  fireEvent.change(screen.getByLabelText('الوصف (بالعربية)'), { target: { value: 'وصف المناقصة' } })
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))
  await waitFor(() => expect(title).toHaveAccessibleDescription(expect.stringContaining('تحقّق من العنوان')))
  expect(title).toHaveFocus()
  expect(title).toHaveAttribute('aria-invalid', 'true')
  expect(screen.getByLabelText('العنوان (بالإنجليزية)')).not.toHaveAttribute('aria-invalid')
  expect(screen.getByLabelText('الموعد النهائي لتقديم العروض')).toHaveAttribute('aria-invalid', 'true')
})

it('saves an Arabic-only draft and opens the missing English translation directly', async () => {
  const user = userEvent.setup()
  await changeAppLocale('ar')
  let draft: EntityTender | undefined
  renderApp('/entity/tenders/new?status=Draft&page=2', false, (path, init) => {
    if (path === entityApi && init?.method === 'POST') {
      const request = JSON.parse(String(init.body)) as TenderDraftRequest
      draft = {
        id: tenderId, governmentEntityId: entityId, status: 'Draft', submissionDeadlineUtc: request.submissionDeadlineUtc!,
        publishedAtUtc: null, translations: request.translations!, canEdit: true,
      }
      return Response.json(draft, { status: 201 })
    }
    return draft ? Response.json(draft) : new Response(null, { status: 404 })
  })

  fireEvent.change(await screen.findByLabelText('العنوان (بالعربية)'), { target: { value: 'معدات مدرسية' } })
  fireEvent.change(screen.getByLabelText('الوصف (بالعربية)'), { target: { value: 'توريد طاولات' } })
  await user.click(screen.getByRole('button', { name: 'بعد ساعتين' }))
  await user.click(screen.getByRole('button', { name: 'حفظ المسودة' }))

  await user.click(await screen.findByRole('link', { name: 'إضافة المحتوى بالإنجليزية' }))
  expect(new URLSearchParams(window.location.search).get('page')).toBe('2')
  expect(new URLSearchParams(window.location.search).get('status')).toBe('Draft')
  const title = await screen.findByLabelText('العنوان (بالإنجليزية)')
  await waitFor(() => expect(title).toHaveFocus())
  expect(title).toHaveAttribute('dir', 'ltr')
  expect(draft?.translations).toEqual([{ language: 'ar', title: 'معدات مدرسية', description: 'توريد طاولات' }])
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
    if (path === `${supplierApi}/issuers`) return Response.json([])
    if (path === supplierApi) return Response.json({ items: [{ ...tender, titles: tender.translations }], hasNextPage: false })
    if (path === `${supplierApi}/${tenderId}`) return Response.json(tender)
    return new Response(null, { status: 404 })
  })

  const tenderLink = await screen.findByRole('link', { name: 'School equipment' })
  expect(tenderLink).toHaveAttribute('href', `/supplier/tenders/${tenderId}`)
  expect(screen.queryByText(tenderId.slice(0, 12))).not.toBeInTheDocument()
  await user.click(tenderLink)
  expect(await screen.findByText('Supply tables')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Create tender' })).not.toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Arabic' }))
  expect(document.documentElement.dir).toBe('rtl')
  const main = within(screen.getByRole('main'))
  expect(main.getByRole('heading', { level: 1, name: 'معدات مدرسية' })).toHaveAttribute('lang', 'ar')
  expect(main.getByText('توريد طاولات')).toBeInTheDocument()
  expect(main.getByText('مديرية التربية')).toBeInTheDocument()
})

it('stores government status and page in the URL and restores them from a tender', async () => {
  const user = userEvent.setup()
  const published: EntityTender = {
    id: tenderId, governmentEntityId: entityId, status: 'Published', submissionDeadlineUtc: '2030-01-01T12:00:00Z',
    publishedAtUtc: '2029-12-01T12:00:00Z',
    translations: [{ language: 'en', title: 'Published equipment tender', description: 'Equipment detail' }], canEdit: false,
  }
  const publishedItem = { ...published, titles: published.translations }
  const requests: string[] = []
  renderApp('/entity/tenders?page=2', false, (path, _init, query) => {
    if (path === `${entityApi}/${tenderId}`) return Response.json(published)
    if (path !== entityApi) return new Response(null, { status: 404 })
    requests.push(query.toString())
    return Response.json({
      items: query.get('status') === 'Published' ? [publishedItem] : [],
      hasNextPage: query.get('page') === '1',
    })
  })

  expect(await screen.findByText('There are no tenders on this page.')).toBeVisible()
  const status = screen.getByLabelText('Tender status')
  status.focus()
  await user.selectOptions(status, 'Published')
  expect(await screen.findByRole('link', { name: 'Published equipment tender' })).toBeVisible()
  expect(status).toHaveFocus()
  expect(document.title).toBe('Entity tenders | E-Procurement System')
  expect(requests.at(-1)).toBe('page=1&status=Published')
  expect(window.location.search).toBe('?status=Published')
  const next = screen.getByRole('button', { name: 'Next' })
  next.focus()
  await user.keyboard('{Enter}')
  const link = await screen.findByRole('link', { name: 'Published equipment tender' })
  expect(next).toHaveFocus()
  link.focus()
  await user.keyboard('{Enter}')
  const detail = await screen.findByRole('heading', { level: 1, name: 'Published equipment tender' })
  await waitFor(() => expect(detail).toHaveFocus())
  expect(document.title).toBe('Published equipment tender | E-Procurement System')
  const back = await screen.findByRole('link', { name: 'Back to tenders' })
  expect(back).toHaveAttribute('href', '/entity/tenders?status=Published&page=2')
  back.focus()
  await user.keyboard('{Enter}')
  const restored = await screen.findByRole('link', { name: 'Published equipment tender' })
  await waitFor(() => expect(restored).toHaveFocus())
  expect(screen.getByLabelText('Tender status')).toHaveValue('Published')
  expect(screen.getByText('Page 2')).toBeVisible()
  expect(requests.at(-1)).toBe('page=2&status=Published')
})

it('focuses the list heading when the previous tender no longer appears in the results', async () => {
  const user = userEvent.setup()
  const tender: EntityTender = {
    id: tenderId, governmentEntityId: entityId, status: 'Draft', submissionDeadlineUtc: '2035-01-01T12:00:00Z',
    publishedAtUtc: null, translations: [{ language: 'en', title: 'Former result', description: 'Details' }], canEdit: true,
  }
  let listed = true
  renderApp('/entity/tenders?status=Draft', false, (path) => {
    if (path === `${entityApi}/${tenderId}`) {
      listed = false
      return Response.json(tender)
    }
    return Response.json({ items: listed ? [{ ...tender, titles: tender.translations }] : [], hasNextPage: false })
  })
  await user.click(await screen.findByRole('link', { name: 'Former result' }))
  await user.click(await screen.findByRole('link', { name: 'Back to tenders' }))
  await screen.findByText('No tenders match these filters.')
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Entity tenders' })).toHaveFocus())
})

it('restores supplier filters from the URL and clears them after a no-match result', async () => {
  const user = userEvent.setup()
  const closingDate = '2031-03-09'
  const requests: URLSearchParams[] = []
  renderApp(`/supplier/tenders?issuingEntityId=${entityId}&closingDate=${closingDate}&page=2`, true, (path, _init, query) => {
    if (path === `${supplierApi}/issuers`) {
      return Response.json([{ id: entityId, nameEn: 'Education Department', nameAr: 'مديرية التربية' }])
    }
    if (path !== supplierApi) return new Response(null, { status: 404 })
    requests.push(query)
    return Response.json({ items: [], hasNextPage: false })
  })

  await screen.findByRole('option', { name: 'Education Department' })
  expect(screen.getByLabelText('Issuing entity')).toHaveValue(entityId)
  const closing = screen.getByLabelText('Closing date')
  expect(closing).toHaveValue(closingDate)
  expect(requests.at(-1)?.get('page')).toBe('2')
  expect(requests.at(-1)?.get('issuingEntityId')).toBe(entityId)
  expect(requests.at(-1)?.get('closingFromUtc')).toBe(new Date(2031, 2, 9).toISOString())
  expect(requests.at(-1)?.get('closingBeforeUtc')).toBe(new Date(2031, 2, 10).toISOString())

  fireEvent.change(closing, { target: { value: '2031-03-10' } })
  expect(await screen.findByText('No tenders match these filters.')).toBeVisible()
  expect(requests.at(-1)?.get('page')).toBe('1')
  expect(new URLSearchParams(window.location.search).get('issuingEntityId')).toBe(entityId)
  await user.click(screen.getByRole('button', { name: 'Clear filters' }))
  expect(await screen.findByText('No published tenders are available to this supplier organization.')).toBeVisible()
  expect(window.location.search).toBe('')
  expect(requests.at(-1)?.toString()).toBe('page=1')
})

it('keeps all unsaved fields through canceled navigation and a failed save, then leaves after saving', async () => {
  const user = userEvent.setup()
  let attempts = 0
  let saved: EntityTender | undefined
  renderApp('/entity/tenders/new', false, (path, init) => {
    if (path === entityApi && init?.method === 'POST') {
      if (++attempts === 1) return new Response(null, { status: 500 })
      const input = JSON.parse(String(init.body)) as TenderDraftRequest
      saved = { id: tenderId, governmentEntityId: entityId, status: 'Draft', canEdit: true, publishedAtUtc: null,
        submissionDeadlineUtc: input.submissionDeadlineUtc!, translations: input.translations! }
      return Response.json(saved, { status: 201 })
    }
    return saved ? Response.json(saved) : new Response(null, { status: 404 })
  })
  const values = [
    ['Title (English)', 'Equipment'], ['Description (English)', 'Purchase equipment'],
    ['Title (Arabic)', 'معدات'], ['Description (Arabic)', 'شراء معدات'],
  ]
  const fields = await Promise.all(values.map(([label]) => screen.findByLabelText(label)))
  expect(window.dispatchEvent(new Event('beforeunload', { cancelable: true }))).toBe(true)
  for (const [index, field] of fields.entries()) fireEvent.change(field, { target: { value: values[index][1] } })
  await user.click(screen.getByRole('button', { name: 'In 2 hours' }))
  const deadline = screen.getByLabelText('Submission deadline')
  const originalDeadline = (deadline as HTMLInputElement).value
  expect(window.dispatchEvent(new Event('beforeunload', { cancelable: true }))).toBe(false)

  for (const name of ['Cancel', 'Back to tenders', 'Home']) {
    await user.click(screen.getByRole('link', { name }))
    const prompt = await screen.findByRole('dialog', { name: 'Unsaved draft changes' })
    await user.click(within(prompt).getByRole('button', { name: 'Keep editing' }))
  }
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(await screen.findByText('Could not save the draft.')).toBeVisible()
  expect(deadline).toHaveValue(originalDeadline)
  for (const [index, field] of fields.entries()) expect(field).toHaveValue(values[index][1])
  await user.click(screen.getByRole('button', { name: 'Save draft' }))
  expect(await screen.findByRole('heading', { level: 1, name: 'Equipment' })).toBeVisible()
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  expect(window.dispatchEvent(new Event('beforeunload', { cancelable: true }))).toBe(true)
})

it('restores supplier availability and sort, and displays deadline-based status on the list and detail', async () => {
  const user = userEvent.setup()
  const requests: URLSearchParams[] = []
  const recent = '2035-04-05T12:15:37Z'
  const expired = '2020-04-05T12:15:37Z'
  renderApp('/supplier/tenders?availability=Closed&page=2', true, (path, _init, query) => {
    if (path === `${supplierApi}/issuers`) return Response.json([])
    const open = query.get('availability') === 'Open' || path.endsWith(`/${tenderId}`)
    const item = {
      id: tenderId, entityNameEn: 'Education', entityNameAr: 'التربية',
      submissionDeadlineUtc: open ? recent : expired, publishedAtUtc: '2019-04-05T12:15:00Z',
      translations: [{ language: 'en', title: 'Procurement', description: 'Details' }],
    }
    if (path === `${supplierApi}/${tenderId}`) return Response.json(item)
    requests.push(query)
    return Response.json({ items: [{ ...item, titles: item.translations }], hasNextPage: false })
  })

  let tender = await screen.findByRole('link', { name: 'Procurement' })
  expect(within(tender.closest('tr')!).getByText('Closed')).toBeVisible()
  await user.selectOptions(screen.getByLabelText('Availability'), 'Open')
  await user.selectOptions(screen.getByLabelText('Sort by'), 'ClosingSoonest')
  tender = await screen.findByRole('link', { name: 'Procurement' })
  expect(within(tender.closest('tr')!).getByText('Open')).toBeVisible()
  expect(requests.at(-1)?.toString()).toBe('page=1&availability=Open&sort=ClosingSoonest')
  await user.click(tender)
  expect(await screen.findByRole('heading', { level: 1, name: 'Procurement' })).toBeVisible()
  expect(screen.getByText('Open')).toBeVisible()
  expect(document.querySelector(`time[datetime="${recent}"]`)).toHaveTextContent(/:37/)
  expect(screen.getByRole('link', { name: 'Back to tenders' })).toHaveAttribute('href',
    '/supplier/tenders?availability=Open&sort=ClosingSoonest')
})

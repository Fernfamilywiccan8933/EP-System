import { apiFetch } from './httpClient'

export type TenderItem = {
  nameEn: string; nameAr: string; quantity: number; unitEn: string; unitAr: string
  descriptionEn?: string | null; descriptionAr?: string | null
}
export type TenderRequirements = { currency: string; technicalWeight: number; items: TenderItem[] }
export type TechnicalRequirement = { requirement: string; page?: number | null; quote?: string | null }
type RequirementFields = {
  requirements?: TenderRequirements | null; hasRequirementsPdf?: boolean; technicalWeight?: number
  technicalChecklist?: TechnicalRequirement[] | null
}
export type ChecklistExtraction = {
  pdfVersion: string; model: string; pagesRead: number; pageCount: number; partial: boolean
  suggestions: (TechnicalRequirement & { reason: string })[]
}
export type ItemExtraction = {
  model: string; pagesRead: number; pageCount: number; partial: boolean
  suggestions: {
    nameEn: string | null; nameAr: string | null; quantity: string | null
    unitEn: string | null; unitAr: string | null; descriptionEn: string | null; descriptionAr: string | null
    page: number; quote: string; reason: string
  }[]
}

export type TenderLanguage = 'ar' | 'en'
export type TenderStatus = 'Draft' | 'Published'
export type TenderTitle = { language: TenderLanguage; title: string }
export type TenderTranslation = TenderTitle & { description: string }
export type TenderPage<T> = { items: T[]; hasNextPage: boolean }
export type TenderIssuer = { id: string; nameEn: string; nameAr: string }
export type SupplierTenderAvailability = 'Open' | 'Closed'
type SupplierTenderFilters = {
  issuingEntityId?: string
  closingFromUtc?: string
  closingBeforeUtc?: string
  availability?: SupplierTenderAvailability
  sort?: 'ClosingSoonest'
}

type TenderListFields = { id: string; submissionDeadlineUtc: string; titles: TenderTitle[] }
type EntityNames = { entityNameEn: string; entityNameAr: string }

export type EntityTenderListItem = TenderListFields & { status: TenderStatus }
export type SupplierTenderListItem = TenderListFields & EntityNames
export type EntityTender = Omit<EntityTenderListItem, 'titles'> & RequirementFields & {
  governmentEntityId: string
  publishedAtUtc: string | null
  translations: TenderTranslation[]
  canEdit: boolean
  requiresItemizedQuote?: boolean
  technicalChecklistNeedsReview?: boolean
  requirementsPdfVersion?: string | null
}
export type SupplierTender = Omit<SupplierTenderListItem, 'titles'> & RequirementFields & {
  publishedAtUtc: string
  translations: TenderTranslation[]
}
export type TenderDraftRequest = {
  submissionDeadlineUtc?: string; translations?: TenderTranslation[]; requirements?: TenderRequirements
  requireItemizedQuote?: boolean; requirementsPdf?: string; removeRequirementsPdf?: boolean
  technicalWeight?: number
  confirmTechnicalChecklist?: { pdfVersion?: string | null; entries: TechnicalRequirement[] }
}

const entityPath = (entityId: string) => `/api/entities/${entityId}/tenders`
const supplierPath = (supplierId: string) => `/api/supplier/organizations/${supplierId}/tenders`

export function listEntityTenders(entityId: string, page: number, status: TenderStatus | undefined, signal: AbortSignal) {
  const query = new URLSearchParams({ page: String(page) })
  if (status) query.set('status', status)
  return apiFetch<TenderPage<EntityTenderListItem>>(`${entityPath(entityId)}?${query}`, { signal })
}

export function listSupplierTenders(supplierId: string, page: number, filters: SupplierTenderFilters, signal: AbortSignal) {
  const query = new URLSearchParams({ page: String(page) })
  for (const [key, value] of Object.entries(filters)) {
    if (value) query.set(key, value)
  }
  return apiFetch<TenderPage<SupplierTenderListItem>>(`${supplierPath(supplierId)}?${query}`, { signal })
}

export function listTenderIssuers(supplierId: string, signal: AbortSignal) {
  return apiFetch<TenderIssuer[]>(`${supplierPath(supplierId)}/issuers`, { signal })
}

export function getEntityTender(entityId: string, tenderId: string, signal: AbortSignal) {
  return apiFetch<EntityTender>(`${entityPath(entityId)}/${tenderId}`, { signal })
}

export function getSupplierTender(supplierId: string, tenderId: string, signal: AbortSignal) {
  return apiFetch<SupplierTender>(`${supplierPath(supplierId)}/${tenderId}`, { signal })
}

export function downloadRequirements(kind: 'entity' | 'supplier', id: string, tenderId: string, signal?: AbortSignal) {
  const path = kind === 'entity' ? entityPath(id) : supplierPath(id)
  return apiFetch<Blob>(`${path}/${tenderId}/requirements-pdf`, { responseType: 'blob', signal })
}

export function encodeRequirementsPdf(pdf: Blob) {
  return new Promise<string>((resolve, reject) => {
    const reader = new FileReader()
    reader.onerror = () => reject(reader.error)
    reader.onload = () => resolve(String(reader.result).split(',', 2)[1])
    reader.readAsDataURL(pdf)
  })
}

export async function extractTechnicalChecklist(entityId: string, pdf: Blob, signal: AbortSignal) {
  const document = await encodeRequirementsPdf(pdf)
  return apiFetch<ChecklistExtraction>(`${entityPath(entityId)}/technical-checklist/extract`, {
    method: 'POST', body: JSON.stringify({ document }), signal,
  })
}

export async function extractTenderItems(entityId: string, pdf: Blob, signal: AbortSignal) {
  const document = await encodeRequirementsPdf(pdf)
  return apiFetch<ItemExtraction>(`${entityPath(entityId)}/items/extract`, {
    method: 'POST', body: JSON.stringify({ document }), signal,
  })
}

export function createTender(entityId: string, draft: TenderDraftRequest) {
  return apiFetch<EntityTender>(entityPath(entityId), { method: 'POST', body: JSON.stringify(draft) })
}

export function updateTender(entityId: string, tenderId: string, draft: TenderDraftRequest) {
  return apiFetch<EntityTender>(`${entityPath(entityId)}/${tenderId}`, { method: 'PATCH', body: JSON.stringify(draft) })
}

export function publishTender(entityId: string, tenderId: string, deadline?: string) {
  return apiFetch<EntityTender>(`${entityPath(entityId)}/${tenderId}/publish`, {
    method: 'POST',
    body: deadline === undefined ? undefined : JSON.stringify({ submissionDeadlineUtc: deadline }),
  })
}

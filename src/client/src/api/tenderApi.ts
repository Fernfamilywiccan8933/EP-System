import { apiFetch } from './httpClient'

export type TenderLanguage = 'ar' | 'en'
export type TenderStatus = 'Draft' | 'Published'
export type TenderTitle = { language: TenderLanguage; title: string }
export type TenderTranslation = TenderTitle & { description: string }
export type TenderPage<T> = { items: T[]; hasNextPage: boolean }

type TenderListFields = { id: string; submissionDeadlineUtc: string; titles: TenderTitle[] }
type EntityNames = { entityNameEn: string; entityNameAr: string }

export type EntityTenderListItem = TenderListFields & { status: TenderStatus }
export type SupplierTenderListItem = TenderListFields & EntityNames
export type EntityTender = Omit<EntityTenderListItem, 'titles'> & {
  governmentEntityId: string
  publishedAtUtc: string | null
  translations: TenderTranslation[]
  canEdit: boolean
}
export type SupplierTender = Omit<SupplierTenderListItem, 'titles'> & {
  publishedAtUtc: string
  translations: TenderTranslation[]
}
export type TenderDraftRequest = { submissionDeadlineUtc?: string; translations?: TenderTranslation[] }

const entityPath = (entityId: string) => `/api/entities/${entityId}/tenders`
const supplierPath = (supplierId: string) => `/api/supplier/organizations/${supplierId}/tenders`

export function listEntityTenders(entityId: string, page: number, signal: AbortSignal) {
  return apiFetch<TenderPage<EntityTenderListItem>>(`${entityPath(entityId)}?page=${page}`, { signal })
}

export function listSupplierTenders(supplierId: string, page: number, signal: AbortSignal) {
  return apiFetch<TenderPage<SupplierTenderListItem>>(`${supplierPath(supplierId)}?page=${page}`, { signal })
}

export function getEntityTender(entityId: string, tenderId: string, signal: AbortSignal) {
  return apiFetch<EntityTender>(`${entityPath(entityId)}/${tenderId}`, { signal })
}

export function getSupplierTender(supplierId: string, tenderId: string, signal: AbortSignal) {
  return apiFetch<SupplierTender>(`${supplierPath(supplierId)}/${tenderId}`, { signal })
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

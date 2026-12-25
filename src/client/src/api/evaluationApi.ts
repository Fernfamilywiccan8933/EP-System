import { apiFetch } from './httpClient'
import type { BidQuote } from './bidApi'
import type { TechnicalRequirement, TenderPage } from './tenderApi'

export type OpeningStatus = {
  technicalOpenedAtUtc: string | null
  financialOpenedAtUtc: string | null
  currency: string | null
  canReviewTechnical: boolean
  canReviewFinancial: boolean
  canOpen: boolean
  canManageCommittee: boolean
  tenderCurrency?: string | null
  financialReviewsLocked?: boolean
  technicalPassingScore: number
}
export type CommitteeMember = { membershipId: string; email: string; canReviewTechnical: boolean; canReviewFinancial: boolean }
export type TechnicalEvaluation = { passed: boolean; qualityScore: number | null; notes: string }
export type FinancialEvaluation = { price: number; notes: string }
export type TechnicalComparison = {
  pagesRead: number; pageCount: number | null; partial: boolean
  findings: {
    requirement: TechnicalRequirement
    finding: {
      number: number; status: 'evidence_found' | 'possible_mismatch' | 'not_found' | 'needs_review'
      reason: string; page: number | null; quote: string | null
    }
  }[]
}
export type AdvisoryResult = { model: string; summary: string | null; reviewPoints: string[]; comparison?: TechnicalComparison | null }
type SubmittedBid = { id: string; submittedAtUtc: string }
export type TechnicalBid = SubmittedBid & { hasTechnicalDocument: boolean; evaluation: TechnicalEvaluation | null }
export type FinancialBid = SubmittedBid & { hasFinancialDocument: boolean; evaluation: FinancialEvaluation | null; quote?: BidQuote | null }

export function evaluationApi(entityId: string, tenderId: string) {
  const tender = `/api/entities/${entityId}/tenders/${tenderId}`
  const opening = `${tender}/opening`
  return {
    get: (signal: AbortSignal) => apiFetch<OpeningStatus>(opening, { signal }),
    committee: (signal: AbortSignal) => apiFetch<CommitteeMember[]>(`${tender}/committee`, { signal }),
    assign: (email: string, canReviewTechnical: boolean, canReviewFinancial: boolean) => apiFetch<CommitteeMember>(`${tender}/committee`, { method: 'POST', body: JSON.stringify({ email, canReviewTechnical, canReviewFinancial }) }),
    remove: (id: string) => apiFetch<void>(`${tender}/committee/${id}`, { method: 'DELETE' }),
    openTechnical: () => apiFetch(`${opening}/technical`, { method: 'POST' }),
    openFinancial: (currency: string) => apiFetch(`${opening}/financial`, { method: 'POST', body: JSON.stringify({ currency }) }),
    technicalBids: (page: number, signal: AbortSignal) =>
      apiFetch<TenderPage<TechnicalBid>>(`${opening}/technical/bids?page=${page}`, { signal }),
    financialBids: (page: number, signal: AbortSignal) =>
      apiFetch<TenderPage<FinancialBid>>(`${opening}/financial/bids?page=${page}`, { signal }),
    download: (type: 'technical' | 'financial', id: string) =>
      apiFetch<Blob>(`${opening}/${type}/bids/${id}/document`, { responseType: 'blob' }),
    analyze: (type: 'technical' | 'financial', id: string) =>
      apiFetch<AdvisoryResult>(`${opening}/${type}/bids/${id}/advisory`, { method: 'POST' }),
    saveTechnical: (id: string, evaluation: { qualityScore: number; notes: string }) =>
      apiFetch<TechnicalEvaluation>(`${opening}/technical/bids/${id}/evaluation`, { method: 'PUT', body: JSON.stringify(evaluation) }),
    saveFinancial: (id: string, evaluation: { price?: number; notes: string }) =>
      apiFetch<FinancialEvaluation>(`${opening}/financial/bids/${id}/evaluation`, { method: 'PUT', body: JSON.stringify(evaluation) }),
  }
}
export type EvaluationApi = ReturnType<typeof evaluationApi>

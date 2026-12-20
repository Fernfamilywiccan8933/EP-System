import { apiFetch } from './httpClient'

export const bidEnvelopes = ['technical', 'financial'] as const
export type BidEnvelope = typeof bidEnvelopes[number]
export const maxEnvelopeBytes = 5 * 1024 * 1024

export type BidQuote = { currency: string; lines: { unitPrice: number; lineTotal: number }[]; total: number }
export type BidReceipt = { id: string; tenderId: string; supplierId: string; submittedAtUtc: string; quote?: BidQuote | null }
export type BidDocument = { id: string; envelope: 'Technical' | 'Financial'; uploadedAtUtc: string }
type BidWorkspace = { receipt: BidReceipt | null; documents: BidDocument[] }

export const envelopeOf = (document: BidDocument) => document.envelope.toLowerCase() as BidEnvelope

function bidPath(supplierId: string, tenderId: string) {
  return `/api/supplier/organizations/${encodeURIComponent(supplierId)}/tenders/${encodeURIComponent(tenderId)}/bid`
}

export function getBidWorkspace(supplierId: string, tenderId: string, signal: AbortSignal) {
  return apiFetch<BidWorkspace>(`${bidPath(supplierId, tenderId)}/documents`, { signal })
}

export function uploadBidDocument(supplierId: string, tenderId: string, envelope: BidEnvelope, file: File, signal: AbortSignal) {
  return apiFetch<BidDocument>(`${bidPath(supplierId, tenderId)}/documents/${envelope}`, {
    method: 'PUT', body: file, headers: { 'Content-Type': 'application/pdf' }, signal,
  })
}

export function submitFinalBid(supplierId: string, tenderId: string, signal: AbortSignal, unitPrices?: number[]) {
  return apiFetch<BidReceipt>(bidPath(supplierId, tenderId), {
    method: 'POST', signal, body: unitPrices ? JSON.stringify({ unitPrices }) : undefined,
  })
}

export function downloadBidDocument(supplierId: string, tenderId: string, envelope: BidEnvelope, signal: AbortSignal) {
  return apiFetch<Blob>(`${bidPath(supplierId, tenderId)}/documents/${envelope}`, { responseType: 'blob', signal })
}

import type { TenderItem, TenderRequirements } from '../../api/tenderApi'
import type { BidQuote } from '../../api/bidApi'

export type DraftItem = Omit<TenderItem, 'quantity'> & { quantity: string }
export type DraftRequirements = { currency: string; items: DraftItem[] }
export const maximumTenderItems = 100
export const tenderItemFields = ['nameEn', 'nameAr', 'quantity', 'unitEn', 'unitAr', 'descriptionEn', 'descriptionAr'] as const

export function invalidTenderItemField(item: DraftItem, field: typeof tenderItemFields[number]): boolean {
  const value = item[field]?.trim() ?? ''
  if (field === 'quantity') return !/^\d+(\.\d{1,3})?$/.test(value) || Number(value) <= 0 || Number(value) > 1_000_000_000
  if (field === 'descriptionEn' || field === 'descriptionAr') return value.length > 2000
  return !value || value.length > (field === 'unitEn' || field === 'unitAr' ? 40 : 200)
}

export function initialRequirements(requirements?: TenderRequirements | null): DraftRequirements {
  return {
    currency: requirements?.currency ?? '',
    items: requirements?.items.map(item => ({ ...item, quantity: String(item.quantity) })) ?? [],
  }
}

export function normalizeDecimalInput(value: string) {
  return value.replace(/[٠-٩]/g, digit => String('٠١٢٣٤٥٦٧٨٩'.indexOf(digit)))
    .replace(/[۰-۹]/g, digit => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(digit))).replaceAll('٫', '.')
}

export function weightInHundredths(value: string): number | undefined {
  const normalized = normalizeDecimalInput(value.trim())
  if (!/^\d{1,3}(\.\d{1,2})?$/.test(normalized)) return
  const hundredths = Math.round(Number(normalized) * 100)
  return hundredths <= 10_000 ? hundredths : undefined
}

export function formattedWeights(technical: number, locale: string) {
  const format = new Intl.NumberFormat(locale, { maximumFractionDigits: 2 })
  return { technical: format.format(technical), price: format.format(100 - technical) }
}

export function previewQuote(requirements: TenderRequirements, unitPrices: string[]): BidQuote | undefined {
  if (requirements.items.some((_, index) =>
    !/^\d{1,12}(\.\d{1,2})?$/.test(unitPrices[index] ?? '') || Number(unitPrices[index]) <= 0)) return
  const lines = requirements.items.map((item, index) => {
    const unitPrice = Number(unitPrices[index])
    const cents = BigInt(Math.round(unitPrice * 100))
    const quantity = BigInt(Math.round(item.quantity * 1000))
    return { unitPrice, cents: (cents * quantity + 500n) / 1000n }
  })
  const total = lines.reduce((sum, line) => sum + line.cents, 0n)
  if (total <= 0n || total > 99999999999999n) return
  return {
    currency: requirements.currency, total: Number(total) / 100,
    lines: lines.map(line => ({ unitPrice: line.unitPrice, lineTotal: Number(line.cents) / 100 })),
  }
}

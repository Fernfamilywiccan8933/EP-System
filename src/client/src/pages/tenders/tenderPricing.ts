import type { TenderItem, TenderRequirements } from '../../api/tenderApi'
import type { BidQuote } from '../../api/bidApi'

export type DraftItem = Omit<TenderItem, 'quantity'> & { quantity: string }
export type DraftRequirements = { currency: string; technicalWeight: number; items: DraftItem[] }

export function initialRequirements(requirements?: TenderRequirements | null): DraftRequirements {
  return {
    currency: requirements?.currency ?? '', technicalWeight: requirements?.technicalWeight ?? 60,
    items: requirements?.items.map(item => ({ ...item, quantity: String(item.quantity) })) ?? [],
  }
}

export function normalizeDecimalInput(value: string) {
  return value.replace(/[٠-٩]/g, digit => String('٠١٢٣٤٥٦٧٨٩'.indexOf(digit)))
    .replace(/[۰-۹]/g, digit => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(digit))).replaceAll('٫', '.')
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

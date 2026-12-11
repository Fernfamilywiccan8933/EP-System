import { useTranslation } from 'react-i18next'

export function Pagination({ label, page, totalPages, hasNext, pending = false, onPageChange }: {
  label: string
  page: number
  totalPages?: number
  hasNext: boolean
  pending?: boolean
  onPageChange: (page: number) => void
}) {
  const { t, i18n } = useTranslation()
  const format = new Intl.NumberFormat(i18n.language)
  const previousDisabled = pending || page < 2
  const nextDisabled = pending || !hasNext

  return (
    <nav aria-label={label} className="pagination">
      <button type="button" className="btn btn--secondary" aria-disabled={previousDisabled}
        onClick={() => { if (!previousDisabled) onPageChange(page - 1) }}>
        {t('common.pagination.previous')}
      </button>
      <span role="status">
        {totalPages === undefined
          ? t('common.pagination.page', { page: format.format(page) })
          : t('common.pagination.pageOf', { page: format.format(page), total: format.format(totalPages) })}
      </span>
      <button type="button" className="btn btn--secondary" aria-disabled={nextDisabled}
        onClick={() => { if (!nextDisabled) onPageChange(page + 1) }}>
        {t('common.pagination.next')}
      </button>
    </nav>
  )
}

import { useId } from 'react'
import { useTranslation } from 'react-i18next'
import { ScrollableTable } from '../../components/ScrollableTable'
import { RecordDetails } from '../../components/RecordDetails'
import { shortReference } from '../../components/shortReference'
import { TenderDate } from './TenderElements'

type Ranking = {
  bidId: string; rank: number; technicalScore: number; price: number; priceScore: number
  weightedTechnical: number; weightedPrice: number; totalScore: number
}
export type OfficialRun = {
  id: string; runAtUtc: string; currency: string; technicalWeight: number; priceWeight: number
  ranking: Ranking[]; excludedBids: string[]
}

export function ScoreRanking({ run }: { run: OfficialRun }) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const number = new Intl.NumberFormat(i18n.language, { maximumFractionDigits: 4 })
  return <>
      <p role="status">{t('pricing.scored')} <TenderDate value={run.runAtUtc} exact /></p>
      <p>{t('pricing.weight', { technical: number.format(run.technicalWeight), price: number.format(run.priceWeight) })}</p>
      <p>{t('pricing.excluded', { count: run.excludedBids.length, bids: number.format(run.excludedBids.length) })}</p>
      <h3 id={`${id}-ranking`}>{t('pricing.ranking')}</h3>
      <ScrollableTable labelledBy={`${id}-ranking`}>
        <table className="data-table">
          <thead><tr>{['rank', 'bid', 'technicalScore', 'total', 'priceScore', 'weightedTechnical', 'weightedPrice', 'totalScore']
            .map(column => <th scope="col" key={column}>{t(`pricing.${column}`)}</th>)}</tr></thead>
          <tbody>{run.ranking.map(row => <tr key={row.bidId}>
            <td>{number.format(row.rank)}</td><td>
              <bdi className="reference" dir="ltr">{shortReference(row.bidId)}</bdi>
              <RecordDetails recordId={row.bidId} />
            </td>
            <td>{number.format(row.technicalScore)}</td><td><bdi>{number.format(row.price)} {run.currency}</bdi></td>
            <td>{number.format(row.priceScore)}</td><td>{number.format(row.weightedTechnical)}</td>
            <td>{number.format(row.weightedPrice)}</td><td>{number.format(row.totalScore)}</td>
          </tr>)}</tbody>
        </table>
      </ScrollableTable>
    </>
}

import { useCallback, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router-dom'
import { Permissions } from '../../api/permissions'
import { getEntityTender, getSupplierTender, publishTender, type EntityTender } from '../../api/tenderApi'
import { useAuth } from '../../auth/AuthContext'
import { ForbiddenPanel } from '../../components/ForbiddenPanel'
import { LoadingPanel } from '../../components/LoadingPanel'
import { TenderDraftForm } from './TenderDraftForm'
import { DeadlineField, TenderDate, TenderError, TenderStatusBadge } from './TenderElements'
import { direction, languageFor, localDateInput, translated, validFutureDeadline } from './tenderPresentation'
import { useTenderRequest } from './useTenderRequest'

export function NewEntityTenderPage() {
  const { capabilities } = useAuth()
  const entityId = capabilities?.activeGovernmentEntityId
  return entityId ? <TenderDraftForm key={entityId} entityId={entityId} /> : <ForbiddenPanel />
}

export function EntityTenderPage({ edit = false }: { edit?: boolean }) {
  const { capabilities } = useAuth()
  const entityId = capabilities?.activeGovernmentEntityId
  const { tenderId } = useParams()
  if (!entityId || !tenderId) return <ForbiddenPanel />
  return <EntityTenderRecord key={`${entityId}/${tenderId}/${edit}`} entityId={entityId} tenderId={tenderId} edit={edit} />
}

function EntityTenderRecord({ entityId, tenderId, edit }: { entityId: string; tenderId: string; edit: boolean }) {
  const load = useCallback((signal: AbortSignal) => getEntityTender(entityId, tenderId, signal), [entityId, tenderId])
  const { state, retry } = useTenderRequest(load)
  if (state.status === 'loading') return <LoadingPanel />
  if (state.status === 'failed') return <TenderError error={state.error} retry={retry} />
  if (edit) return state.data.canEdit ? <TenderDraftForm entityId={entityId} tender={state.data} /> : <ForbiddenPanel />
  return <EntityTenderDetail entityId={entityId} initial={state.data} />
}

function EntityTenderDetail({ entityId, initial }: { entityId: string; initial: EntityTender }) {
  const { t, i18n } = useTranslation()
  const { hasPermission } = useAuth()
  const [tender, setTender] = useState(initial)
  const [published, setPublished] = useState(false)
  const locale = languageFor(i18n.language)
  const title = translated(tender.translations, locale)
  const canPublish = tender.status === 'Draft' && hasPermission(Permissions.entityTendersPublish)

  return (
    <section className="page tender-page">
      <Link className="tender-back" to="/entity/tenders">{t('tenders.backToList')}</Link>
      <header className="tender-heading">
        <div>
          <h1 className="page__title" lang={title?.language} dir={title ? direction(title.language) : undefined}>
            {title?.title ?? t('tenders.untitled')}
          </h1>
          <TenderStatusBadge status={tender.status} />
        </div>
        {tender.canEdit ? <Link className="btn btn--secondary tender-button-link" to={`/entity/tenders/${tender.id}/edit`}>{t('tenders.edit')}</Link> : null}
      </header>
      {published ? <p className="tender-success" role="status">{t('tenders.publishedSuccess')}</p> : null}
      <TenderDates deadline={tender.submissionDeadlineUtc} published={tender.publishedAtUtc} />
      <div className="tender-translations">
        {tender.translations.map((translation) => (
          <article className="tender-panel" key={translation.language}>
            <h2>{t(`tenders.languages.${translation.language}`)}</h2>
            <div lang={translation.language} dir={direction(translation.language)}>
              <h3>{translation.title}</h3>
              <p className="tender-description">{translation.description}</p>
            </div>
          </article>
        ))}
      </div>
      {canPublish ? (
        tender.translations.length === 2 ? <PublishForm entityId={entityId} tender={tender}
          onPublished={(result) => { setTender(result); setPublished(true) }} />
          : <p className="tender-hint">{t('tenders.bothToPublish')}</p>
      ) : null}
    </section>
  )
}

function PublishForm({ entityId, tender, onPublished }: {
  entityId: string; tender: EntityTender; onPublished: (published: EntityTender) => void
}) {
  const { t } = useTranslation()
  const original = localDateInput(new Date(tender.submissionDeadlineUtc))
  const [deadline, setDeadline] = useState(original)
  const [publishing, setPublishing] = useState(false)
  const [invalidDeadline, setInvalidDeadline] = useState(false)
  const [error, setError] = useState<unknown>(null)

  async function publish(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (publishing) return
    setError(null)
    const changed = deadline !== original
    const replacement = changed ? validFutureDeadline(deadline) : undefined
    if (changed ? !replacement : Date.parse(tender.submissionDeadlineUtc) <= Date.now()) {
      setInvalidDeadline(true)
      return
    }

    setInvalidDeadline(false)
    setPublishing(true)
    try {
      onPublished(await publishTender(entityId, tender.id, replacement))
    } catch (failure) {
      setError(failure)
    } finally {
      setPublishing(false)
    }
  }

  return (
    <form className="tender-form tender-panel" noValidate onSubmit={(event) => { void publish(event) }}>
      <h2>{t('tenders.publication')}</h2>
      <p className="tender-hint">{t('tenders.publishHint')}</p>
      <DeadlineField value={deadline} onChange={setDeadline} disabled={publishing} />
      {invalidDeadline ? <p role="alert" className="form-card__error">{t('tenders.futureDeadline')}</p> : null}
      {error ? <TenderError error={error} action="publishFailed" /> : null}
      <div><button type="submit" className="btn btn--primary" disabled={publishing}>
        {publishing ? t('common.loading') : t('tenders.publish')}
      </button></div>
    </form>
  )
}

export function SupplierTenderPage() {
  const { capabilities } = useAuth()
  const supplierId = capabilities?.supplierOrganizationId
  const { tenderId } = useParams()
  if (!supplierId || !tenderId) return <ForbiddenPanel />
  return <SupplierTenderDetail key={`${supplierId}/${tenderId}`} supplierId={supplierId} tenderId={tenderId} />
}

function SupplierTenderDetail({ supplierId, tenderId }: { supplierId: string; tenderId: string }) {
  const { t, i18n } = useTranslation()
  const load = useCallback((signal: AbortSignal) => getSupplierTender(supplierId, tenderId, signal), [supplierId, tenderId])
  const { state, retry } = useTenderRequest(load)
  if (state.status === 'loading') return <LoadingPanel />
  const back = <Link className="tender-back" to="/supplier/tenders">{t('tenders.backToList')}</Link>
  if (state.status === 'failed') return <section className="page tender-page">{back}<TenderError error={state.error} retry={retry} /></section>

  const tender = state.data
  const locale = languageFor(i18n.language)
  const translation = translated(tender.translations, locale)
  return (
    <section className="page tender-page">
      {back}
      <header>
        <p className="tender-hint">{locale === 'ar' ? tender.entityNameAr : tender.entityNameEn}</p>
        <h1 className="page__title" lang={translation?.language} dir={translation ? direction(translation.language) : undefined}>
          {translation?.title ?? t('tenders.untitled')}
        </h1>
      </header>
      <TenderDates deadline={tender.submissionDeadlineUtc} published={tender.publishedAtUtc} />
      {translation ? (
        <article className="tender-panel">
          <h2>{t('tenders.descriptionHeading')}</h2>
          <p className="tender-description" lang={translation.language} dir={direction(translation.language)}>{translation.description}</p>
        </article>
      ) : null}
    </section>
  )
}

function TenderDates({ deadline, published }: { deadline: string; published: string | null }) {
  const { t } = useTranslation()
  return (
    <dl className="tender-dates">
      <div><dt>{t('tenders.deadline')}</dt><dd><TenderDate value={deadline} /></dd></div>
      {published ? <div><dt>{t('tenders.publishedAt')}</dt><dd><TenderDate value={published} /></dd></div> : null}
    </dl>
  )
}

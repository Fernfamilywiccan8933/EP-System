import { OfficialScoringPanel } from './OfficialScoringPanel'
import { TenderAwardPanel } from './TenderAwardPanel'
import { RequirementsSummary } from './TenderRequirements'
import { SupplierBidPanel } from './SupplierBidPanel'
import { lazy, Suspense, useCallback, useId, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useParams } from 'react-router-dom'
import { ApiError } from '../../api/httpClient'
import { Permissions } from '../../api/permissions'
import { downloadRequirements, getEntityTender, getSupplierTender, publishTender, type EntityTender, type TenderLanguage } from '../../api/tenderApi'
import { useApiRequest } from '../../api/useApiRequest'
import { useAuth } from '../../auth/AuthContext'
import { ForbiddenPanel } from '../../components/ForbiddenPanel'
import { LoadingPanel } from '../../components/LoadingPanel'
import { RecordDetails } from '../../components/RecordDetails'
import { TenderDraftForm } from './TenderDraftForm'
import { DeadlineField, SupplierTenderStatus, TenderDate, TenderError, TenderReadiness, TenderStatusBadge } from './TenderElements'
import { direction, languageFor, localDateInput, translated, validFutureDeadline } from './tenderPresentation'
import { tenderApiFieldErrors, translationReady } from './tenderValidation'
import { useTenderClock } from './useTenderClock'
import { formattedWeights } from './tenderPricing'
import { useTenderFieldFeedback } from './useTenderFieldFeedback'

const TenderEvaluationPanel = lazy(async () => ({
  default: (await import('./TenderEvaluationPanel')).TenderEvaluationPanel,
}))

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
  const { t } = useTranslation()
  const { search } = useLocation()
  const load = useCallback((signal: AbortSignal) => getEntityTender(entityId, tenderId, signal), [entityId, tenderId])
  const { state, retry } = useApiRequest(load)
  if (state.status === 'loading') return <LoadingPanel />
  if (state.status === 'failed' && state.error instanceof ApiError && state.error.status === 403) return <ForbiddenPanel />
  if (state.status === 'failed') return (
    <section className="page tender-page">
      <Link className="tender-back" to={{ pathname: '/entity/tenders', search }}>{t('tenders.backToList')}</Link>
      <h1 className="page__title">{t('tenders.detailHeading')}</h1>
      <TenderError error={state.error} retry={retry} />
    </section>
  )
  if (edit) return state.data.canEdit ? <TenderDraftForm entityId={entityId} tender={state.data} /> : <ForbiddenPanel />
  return <EntityTenderDetail entityId={entityId} initial={state.data} />
}

function EntityTenderDetail({ entityId, initial }: { entityId: string; initial: EntityTender }) {
  const { t, i18n } = useTranslation()
  const { search } = useLocation()
  const { hasPermission } = useAuth()
  const [tender, setTender] = useState(initial)
  const [published, setPublished] = useState(false)
  const [scored, setScored] = useState(false)
  const locale = languageFor(i18n.language)
  const title = translated(tender.translations, locale)
  const isDraft = tender.status === 'Draft'
  const now = useTenderClock()
  const canPublish = isDraft && hasPermission(Permissions.entityTendersPublish)
  const canAward = !isDraft && hasPermission(Permissions.entityAwardsDecide)
  const ready = {
    en: translationReady(tender.translations.find((translation) => translation.language === 'en')),
    ar: translationReady(tender.translations.find((translation) => translation.language === 'ar')),
    deadline: Date.parse(tender.submissionDeadlineUtc) > now,
  }
  const missingItems = tender.requiresItemizedQuote && !tender.requirements
  const canReviewPublication = canPublish && ready.en && ready.ar && !missingItems && !tender.technicalChecklistNeedsReview
  const editPath = `/entity/tenders/${tender.id}/edit`

  function addTranslation(language: TenderLanguage) {
    const editQuery = new URLSearchParams(search)
    editQuery.set('language', language)
    return <Link className="btn btn--secondary tender-button-link" to={{ pathname: editPath, search: editQuery.toString() }}>
      {t(`tenders.readiness.add.${language}`)}
    </Link>
  }

  return (
    <section className="page tender-page">
      <Link className="tender-back" to={{ pathname: '/entity/tenders', search }}>{t('tenders.backToList')}</Link>
      <header className="tender-heading">
        <div>
          <h1 className="page__title" lang={title?.language} dir={title ? direction(title.language) : undefined}>
            {title?.title ?? t('tenders.untitled')}
          </h1>
          <TenderStatusBadge status={tender.status} />
        </div>
        {tender.canEdit ? <Link className="btn btn--secondary tender-button-link" to={{ pathname: editPath, search }}>{t('tenders.edit')}</Link> : null}
      </header>
      <RecordDetails recordId={tender.id} />
      {published ? <p className="tender-success" role="status">{t('tenders.publishedSuccess')}</p> : null}
      {isDraft && !canReviewPublication ? (
        <TenderReadiness ready={ready} actions={tender.canEdit ? { en: addTranslation('en'), ar: addTranslation('ar') } : undefined} />
      ) : null}
      <div className="detail-grid">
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
      </div>
      <RequirementsSummary requirements={tender.requirements} checklist={tender.technicalChecklist} download={tender.hasRequirementsPdf
        ? () => downloadRequirements('entity', entityId, tender.id) : undefined} />
      {!canReviewPublication && <TenderWeights technical={tender.technicalWeight ?? tender.requirements?.technicalWeight ?? 60} />}
      {missingItems && isDraft && <p className="tender-hint">{t('pricing.itemsBeforePublication')}</p>}
      {isDraft && tender.technicalChecklistNeedsReview && <div className="tender-panel">
        <p>{t('technicalChecklist.reconfirm')}</p>
        {tender.canEdit && <Link to={{ pathname: editPath, search }}>{t('tenders.edit')}</Link>}
      </div>}
      {!isDraft && (
        <Suspense fallback={<LoadingPanel />}>
          <TenderEvaluationPanel key={String(scored)} entityId={entityId} tenderId={tender.id}
            deadline={tender.submissionDeadlineUtc} now={now} requirements={tender.requirements} />
        </Suspense>
      )}
      {!isDraft && hasPermission(Permissions.entityScoringRunOfficial)
        && <OfficialScoringPanel entityId={entityId} tenderId={tender.id} onRun={() => setScored(true)} showRanking={!canAward} />}
      {canAward
        && <TenderAwardPanel key={String(scored)} entityId={entityId} tenderId={tender.id} />}
      {canReviewPublication ? <PublishForm entityId={entityId} tender={tender} now={now}
        onPublished={(result) => { setTender(result); setPublished(true) }} />
        : canPublish && (!ready.en || !ready.ar) ? <p className="tender-hint">{t(tender.canEdit ? 'tenders.bothToPublish' : 'tenders.askDraftEditor')}</p> : null}
    </section>
  )
}

function PublishForm({ entityId, tender, now, onPublished }: {
  entityId: string; tender: EntityTender; now: number; onPublished: (published: EntityTender) => void
}) {
  const { t, i18n } = useTranslation()
  const { entityMemberships } = useAuth()
  const headingId = useId()
  const lockMessageId = useId()
  const { errors, form, showErrors, clearError } = useTenderFieldFeedback()
  const original = localDateInput(new Date(tender.submissionDeadlineUtc))
  const [deadline, setDeadline] = useState(original)
  const [publishing, setPublishing] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const entity = entityMemberships.find((membership) => membership.governmentEntityId === entityId)
  const organization = languageFor(i18n.language) === 'ar'
    ? entity?.nameAr || entity?.nameEn || entity?.entityCode || t('common.governmentEntity')
    : entity?.nameEn || entity?.nameAr || entity?.entityCode || t('common.governmentEntity')
  const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone
  const deadlineForReview = deadline === original ? tender.submissionDeadlineUtc : validFutureDeadline(deadline, now)
  const deadlineReady = Boolean(!errors.deadline && deadlineForReview && Date.parse(deadlineForReview) > now)

  async function publish(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (publishing) return
    setError(null)
    const changed = deadline !== original
    const replacement = changed ? validFutureDeadline(deadline) : undefined
    if (changed ? !replacement : Date.parse(tender.submissionDeadlineUtc) <= Date.now()) {
      showErrors({ deadline: 'futureDeadline' })
      return
    }

    showErrors({})
    setPublishing(true)
    try {
      onPublished(await publishTender(entityId, tender.id, replacement))
    } catch (failure) {
      const invalid = tenderApiFieldErrors(failure)
      if (invalid.deadline) showErrors(invalid)
      else setError(failure)
    } finally {
      setPublishing(false)
    }
  }

  return (
    <form ref={form} className="tender-form tender-panel" aria-labelledby={headingId} noValidate onSubmit={(event) => { void publish(event) }}>
      <h2 id={headingId}>{t('tenders.publication')}</h2>
      <TenderReadiness ready={{ en: true, ar: true, deadline: deadlineReady }} />
      <DeadlineField value={deadline} onChange={(value) => { setDeadline(value); clearError('deadline') }}
        disabled={publishing} error={errors.deadline} />
      <dl className="tender-review">
        <div><dt>{t('tenders.activeOrganization')}</dt><dd><bdi>{organization}</bdi></dd></div>
        <div>
          <dt>{t('tenders.deadline')}</dt>
          <dd>{deadlineForReview ? <TenderDate value={deadlineForReview} /> : t('tenders.readiness.incomplete')}</dd>
        </div>
        <div><dt>{t('tenders.reviewTimeZone')}</dt><dd><bdi>{timeZone}</bdi></dd></div>
        <div><dt>{t('pricing.split')}</dt>
          <dd><TenderWeights technical={tender.technicalWeight ?? tender.requirements?.technicalWeight ?? 60} /></dd>
        </div>
      </dl>
      <p id={lockMessageId} className="tender-hint">{t('tenders.publishHint')}</p>
      {error ? <TenderError error={error} action="publishFailed" /> : null}
      <div><button type="submit" className="btn btn--primary" aria-describedby={lockMessageId} disabled={publishing}>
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
  const { search } = useLocation()
  const { hasPermission } = useAuth()
  const load = useCallback((signal: AbortSignal) => getSupplierTender(supplierId, tenderId, signal), [supplierId, tenderId])
  const { state, retry } = useApiRequest(load)
  const now = useTenderClock()
  if (state.status === 'loading') return <LoadingPanel />
  if (state.status === 'failed' && state.error instanceof ApiError && state.error.status === 403) return <ForbiddenPanel />
  const back = <Link className="tender-back" to={{ pathname: '/supplier/tenders', search }}>{t('tenders.backToList')}</Link>
  if (state.status === 'failed') return (
    <section className="page tender-page">
      {back}
      <h1 className="page__title">{t('tenders.detailHeading')}</h1>
      <TenderError error={state.error} retry={retry} />
    </section>
  )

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
      <RecordDetails recordId={tender.id} />
      <div className="detail-grid">
        <TenderDates deadline={tender.submissionDeadlineUtc} published={tender.publishedAtUtc} supplierTime={now} />
        {translation ? (
          <article className="tender-panel">
            <h2>{t('tenders.descriptionHeading')}</h2>
            <p className="tender-description" lang={translation.language} dir={direction(translation.language)}>{translation.description}</p>
          </article>
        ) : null}
      </div>
      <RequirementsSummary requirements={tender.requirements} checklist={tender.technicalChecklist} download={tender.hasRequirementsPdf
        ? () => downloadRequirements('supplier', supplierId, tender.id) : undefined} />
      <TenderWeights technical={tender.technicalWeight ?? tender.requirements?.technicalWeight ?? 60} />
      {hasPermission(Permissions.supplierBidsViewOwn) && <SupplierBidPanel supplierId={supplierId} tenderId={tenderId}
        deadline={tender.submissionDeadlineUtc} now={now} requirements={tender.requirements} canSubmit={hasPermission(Permissions.supplierBidsSubmit)} />}
    </section>
  )
}

function TenderWeights({ technical }: { technical: number }) {
  const { t, i18n } = useTranslation()
  return <span>{t('pricing.weight', formattedWeights(technical, i18n.language))}</span>
}

function TenderDates({ deadline, published, supplierTime }: { deadline: string; published: string | null; supplierTime?: number }) {
  const { t } = useTranslation()
  return (
    <dl className="tender-dates">
      <div><dt>{t('tenders.deadline')}</dt><dd><TenderDate value={deadline} exact={supplierTime !== undefined} /></dd></div>
      {supplierTime !== undefined && (
        <div><dt>{t('tenders.availability.label')}</dt><dd><SupplierTenderStatus deadline={deadline} now={supplierTime} /></dd></div>
      )}
      {published ? <div><dt>{t('tenders.publishedAt')}</dt><dd><TenderDate value={published} /></dd></div> : null}
    </dl>
  )
}

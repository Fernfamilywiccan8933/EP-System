namespace EProcurement.Application.Common;

public static class ErrorCodes
{
    public const string InvalidCredentials = "invalid_credentials";
    public const string AccessDenied = "access_denied";
    public const string NotFound = "not_found";
    public const string InvitationInvalid = "invitation_invalid";
    public const string InvitationPassword = "invitation_password";
    public const string InvitationAccountExists = "invitation_account_exists";
    public const string Conflict = "conflict";
    public const string OrganizationMembershipExists = "organization_membership_exists";
    public const string Validation = "validation";
    public const string Csrf = "csrf";
    public const string TooManyRequests = "too_many_requests";
    public const string Unauthorized = "unauthorized";
    public const string TenderNotDraft = "tender_not_draft";
    public const string BidDocumentsRequired = "bid_documents_required";
    public const string BidDocumentInvalid = "bid_document_invalid";
    public const string BidDocumentTooLarge = "bid_document_too_large";
    public const string BidDocumentStorageUnavailable = "bid_document_storage_unavailable";
    public const string TechnicalEvaluationLocked = "technical_evaluation_locked";
    public const string TechnicalEvaluationInvalid = "technical_evaluation_invalid";
    public const string EvaluationFileRequired = "evaluation_file_required";
    public const string FinancialOpeningIncomplete = "financial_opening_incomplete";
    public const string FinancialEnvelopeSealed = "financial_envelope_sealed";
    public const string FinancialEvaluationInvalid = "financial_evaluation_invalid";
    public const string OpeningBeforeDeadline = "opening_before_deadline";
    public const string TechnicalEnvelopeSealed = "technical_envelope_sealed";
    public const string BidDeadlinePassed = "bid_deadline_passed";
    public const string BidAlreadySubmitted = "bid_already_submitted";
    public const string BidSubmissionUnavailable = "bid_submission_unavailable";
    public const string TenderDeadlinePassed = "tender_deadline_passed";
    public const string TenderTranslationsRequired = "tender_translations_required";
}

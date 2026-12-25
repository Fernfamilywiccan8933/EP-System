using EProcurement.Application.Common;

namespace EProcurement.Api.Errors;

public static class ErrorLocalizer
{
    public static string Localize(string? acceptLanguage, string errorCode, string? fallback)
    {
        var arabic = IsArabic(acceptLanguage);
        return errorCode switch
        {
            "invalid_credentials" => arabic ? "البريد الإلكتروني أو كلمة المرور غير صحيحة." : "Invalid email or password.",
            "access_denied" => arabic ? "تم رفض الوصول." : "Access denied.",
            "not_found" => arabic ? "المورد غير موجود." : "Resource was not found.",
            "conflict" => arabic ? "يتعارض الطلب مع بيانات موجودة." : "A conflicting record already exists.",
            "organization_membership_exists" => arabic ? "هذا الحساب مرتبط بجهة عمل بالفعل." : "This account already belongs to an organization.",
            "validation" => arabic ? "البيانات المرسلة غير صالحة." : "Validation failed.",
            "csrf" => arabic ? "فشل التحقق من الطلب." : "Request verification failed.",
            "too_many_requests" => arabic ? "طلبات كثيرة. حاول لاحقاً." : "Too many requests.",
            "unauthorized" => arabic ? "غير مصرح." : "Unauthorized.",
            "advisory_unavailable" => arabic ? "المساعدة بالذكاء الاصطناعي غير متاحة. حاول مرة أخرى لاحقاً." : "AI advisory is unavailable. Try again later.",
            "advisory_no_text" => arabic ? "تعذّرت قراءة النص من ملف PDF لهذا المغلف." : "The advisory service could not read text from this envelope’s PDF.",
            "checklist_invalid_pdf" => arabic ? "ارفع ملف PDF لا يتجاوز ٥ ميبي بايت." : "Upload a PDF no larger than 5 MiB.",
            "checklist_pdf_changed" => arabic ? "تغيّر ملف المتطلبات. راجع قائمته وأكّدها قبل النشر." : "The requirements PDF changed. Review and confirm its checklist before publishing.",
            "checklist_invalid" => arabic ? "أدخل متطلبًا فنيًا واحدًا إلى ستة عشر متطلبًا. يتطلب كل مصدر رقم صفحة واقتباسًا." : "Enter one to sixteen technical requirements. Each cited source needs a page and quote.",
            ErrorCodes.TenderNotDraft => arabic ? "يمكن تعديل المناقصة أو نشرها فقط عندما تكون مسودة." : "Only a draft tender can be edited or published.",
            ErrorCodes.InvitationInvalid => arabic ? "الدعوة غير صالحة أو انتهت صلاحيتها." : "This invitation is invalid or expired.",
            ErrorCodes.InvitationAccountExists => arabic ? "يوجد حساب بهذا البريد الإلكتروني بالفعل." : "An account for this email already exists.",
            ErrorCodes.InvitationPassword => arabic ? "استخدم ثمانية أحرف على الأقل مع حرف لاتيني كبير وحرف صغير ورقم." : "Use at least eight characters, with an uppercase letter, a lowercase letter, and a digit.",
            ErrorCodes.BidDocumentsRequired => arabic ? "ارفع المستند الفني والمستند المالي قبل تقديم العرض." : "Upload both technical and financial documents before submitting.",
            ErrorCodes.BidDocumentInvalid => arabic ? "ارفع مستنداً بصيغة PDF." : "Upload a PDF document.",
            ErrorCodes.BidDocumentTooLarge => arabic ? "يجب ألا يتجاوز حجم المستند 5 ميبي بايت." : "Bid documents must be 5 MiB or smaller.",
            ErrorCodes.BidDocumentStorageUnavailable => arabic ? "خدمة تخزين مستندات العروض غير متاحة." : "Bid document storage is unavailable.",
            ErrorCodes.TechnicalEvaluationLocked => arabic ? "أُغلقت التقييمات الفنية بعد فتح المغلفات المالية." : "Technical evaluations are locked after financial opening.",
            ErrorCodes.TechnicalEvaluationInvalid => arabic ? "أدخل للعرض الناجح درجة جودة من ٠ إلى ١٠٠ بمنزلتين عشريتين كحد أقصى." : "For a passing bid, enter a quality score from 0 to 100 with up to two decimal places.",
            ErrorCodes.EvaluationFileRequired => arabic ? "يجب توفر الملف قبل تسجيل هذا التقييم." : "The file must be available before recording this evaluation.",
            ErrorCodes.FinancialOpeningIncomplete => arabic ? "قيّم كل العروض النهائية قبل الفتح المالي، ويجب اجتياز عرض واحد على الأقل." : "Review every final bid and pass at least one before financial opening.",
            ErrorCodes.FinancialEnvelopeSealed => arabic ? "المغلفات المالية مختومة." : "Financial envelopes are sealed.",
            "award_reviewer_conflict" => arabic ? "يجب أن يتخذ مسؤول ترسية آخر القرار لأنك قيّمت عروض هذه المناقصة." : "A different award officer must decide this award because you reviewed bids on this tender.",
            ErrorCodes.FinancialEvaluationInvalid => arabic ? "أدخل سعراً موجباً بمنزلتين عشريتين كحد أقصى." : "Enter a positive price with up to two decimal places.",
            ErrorCodes.OpeningBeforeDeadline => arabic ? "يجب أن تكون المناقصة منشورة وأن ينتهي موعد التقديم قبل فتح المغلف الفني." : "The tender must be published and its submission deadline must have passed before technical opening.",
            ErrorCodes.TechnicalEnvelopeSealed => arabic ? "المغلف الفني مختوم حتى فتحه رسمياً." : "The technical envelope stays sealed until it is formally opened.",
            ErrorCodes.BidDeadlinePassed => arabic ? "انتهى الموعد النهائي لتقديم العروض." : "The bid submission deadline has passed.",
            ErrorCodes.BidAlreadySubmitted => arabic ? "سبق لجهة المورد تقديم عرض نهائي لهذه المناقصة." : "Your organization already submitted a final bid for this tender.",
            ErrorCodes.BidSubmissionUnavailable => arabic ? "لم يعد تقديم عرض لهذه المناقصة متاحاً." : "Bid submission is no longer available for this tender.",
            ErrorCodes.TenderDeadlinePassed => arabic ? "يجب نشر المناقصة قبل الموعد النهائي لتقديم العروض." : "Publish the tender before its submission deadline.",
            ErrorCodes.TenderTranslationsRequired => arabic ? "أضف المحتوى بالعربية والإنجليزية قبل نشر المناقصة." : "Add Arabic and English translations before publishing.",
            _ => fallback ?? (arabic ? "حدث خطأ." : "Request failed."),
        };
    }

    public static bool IsArabic(string? acceptLanguage)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguage))
        {
            return false;
        }

        var first = acceptLanguage.Split(',')[0].Split(';')[0].Trim();
        return first.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
    }
}

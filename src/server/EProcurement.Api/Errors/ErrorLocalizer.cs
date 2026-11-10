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
            "validation" => arabic ? "البيانات المرسلة غير صالحة." : "Validation failed.",
            "csrf" => arabic ? "فشل التحقق من الطلب." : "Request verification failed.",
            "too_many_requests" => arabic ? "طلبات كثيرة. حاول لاحقاً." : "Too many requests.",
            "unauthorized" => arabic ? "غير مصرح." : "Unauthorized.",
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

using EProcurement.Application.Tenders;

namespace EProcurement.Infrastructure.Tenders;

internal static class TenderPagination
{
    internal const int PageSize = 25;

    internal static int Offset(int page) => (int)Math.Min(((long)Math.Max(1, page) - 1) * PageSize, int.MaxValue);

    internal static TenderPage<T> ToPage<T>(List<T> rows) => new(rows.Take(PageSize).ToArray(), rows.Count > PageSize);
}

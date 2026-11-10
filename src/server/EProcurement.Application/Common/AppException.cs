namespace EProcurement.Application.Common;

public sealed class AppException : Exception
{
    public AppException(int statusCode, string errorCode, string title)
        : base(title)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Title = title;
    }

    public int StatusCode { get; }

    public string ErrorCode { get; }

    public string Title { get; }
}

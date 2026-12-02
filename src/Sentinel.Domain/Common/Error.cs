namespace Sentinel.Domain.Common;

public enum ErrorKind
{
    None = 0,
    Validation = 1,
    Unauthorized = 2,
    Forbidden = 3,
    NotFound = 4,
    Conflict = 5,
    Unprocessable = 6
}

public sealed record Error(string Code, string Message, ErrorKind Kind)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorKind.None);

    public static Error Validation(string code, string message) =>
        new(code, message, ErrorKind.Validation);

    public static Error Unauthorized(string code, string message) =>
        new(code, message, ErrorKind.Unauthorized);

    public static Error Forbidden(string code, string message) =>
        new(code, message, ErrorKind.Forbidden);

    public static Error NotFound(string code, string message) =>
        new(code, message, ErrorKind.NotFound);

    public static Error Conflict(string code, string message) =>
        new(code, message, ErrorKind.Conflict);

    public static Error Unprocessable(string code, string message) =>
        new(code, message, ErrorKind.Unprocessable);
}

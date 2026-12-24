namespace OnBazr.Application.Common;

public enum ErrorKind { Validation, NotFound, Conflict, Forbidden, Unauthorized }

public sealed record Error(ErrorKind Kind, string Message);

public sealed class Result<T>
{
    private Result(T? value, Error? error) { Value = value; Error = error; }
    public T? Value { get; }
    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Fail(ErrorKind kind, string message) => new(default, new Error(kind, message));
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>The signed-in caller, supplied by the API layer.</summary>
public sealed record CurrentUser(Guid Id, OnBazr.Domain.Users.UserRole Role);

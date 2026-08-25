namespace UrlShortener.ServiceDefaults.Contracts;

public sealed record Error(string Code, string Description, string? Value = null);

/// <summary>
/// Success/failure carrier. Immutable by construction: there is no public mutator, so a
/// value that reports IsSuccess can never later be turned into a failure by a caller
/// holding a reference to it. A failure with zero errors is rejected at construction —
/// it would otherwise report IsSuccess == true, which is always a caller bug rather than
/// a runtime condition, hence an exception instead of a silently-wrong Result.
/// </summary>
public sealed class Result<T>
{
    private readonly HashSet<Error> _errors;

    private Result(HashSet<Error> errors)
    {
        if (errors.Count == 0)
        {
            throw new ArgumentException("A failure Result must carry at least one error.", nameof(errors));
        }

        _errors = [.. errors];
        IsSuccess = false;
    }

    private Result(Error error) : this([error])
    {
    }

    private Result(T data)
    {
        _errors = [];
        IsSuccess = true;
        Data = data;
    }

    public bool IsSuccess { get; }

    public IReadOnlyCollection<Error> Errors => _errors;

    public T? Data { get; }

    public static Result<T> Failure(HashSet<Error> errors) => new(errors);

    public static Result<T> Failure(Error error) => new(error);

    public static Result<T> Failure(IReadOnlyCollection<Error> errors) => new([.. errors]);

    public static Result<T> Success(T data) => new(data);
}

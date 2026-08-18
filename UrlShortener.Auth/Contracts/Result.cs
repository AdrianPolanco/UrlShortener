using System.Net;

namespace UrlShortener.Auth.Contracts;

public record Error(string Code, string Description, string? Value = null);
public class Result<T>
{
    private Result(HashSet<Error> errors)
    {
        _errors = errors.ToHashSet();
    }

    private Result(Error error)
    {
        _errors.Add(error);
    }

    private Result(T data)
    {
        Data = data;
    }

    public bool IsSuccess => !_errors.Any();
    private HashSet<Error> _errors = new();
    public IReadOnlyCollection<Error> Errors => _errors;
    public T? Data { get; private init; }

    public void AddError(Error error) => _errors.Add(error);
    public static Result<T> Failure(HashSet<Error> errors) => new(errors);
    public static Result<T> Failure(Error error) => new(error);
    public static Result<T> Success(T data) => new(data);
}
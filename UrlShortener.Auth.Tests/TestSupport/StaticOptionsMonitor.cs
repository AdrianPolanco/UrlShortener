using Microsoft.Extensions.Options;

namespace UrlShortener.Auth.Tests.TestSupport;

/// <summary>
/// The simplest possible IOptionsMonitor&lt;T&gt; for unit tests that don't need
/// reload/OnChange behaviour — just a fixed CurrentValue handed to a constructor.
/// </summary>
public sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue { get; } = value;

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

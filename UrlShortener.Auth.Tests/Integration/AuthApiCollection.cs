using Xunit;

namespace UrlShortener.Auth.Tests.Integration;

/// <summary>
/// Shares one AuthApiFactory (one Postgres container, one hosted Program) across every
/// integration test class instead of each declaring its own IClassFixture&lt;AuthApiFactory&gt;.
/// Two independent WebApplicationFactory&lt;Program&gt; instances hosting the *same* entry
/// point concurrently — which is what happened as soon as a second integration test class
/// existed — confuses WebApplicationFactory's HostFactoryResolver (it hooks a single
/// process-wide DiagnosticListener), surfacing as "The entry point exited without ever
/// building an IHost" on whichever instance loses the race. A shared xUnit collection
/// serializes test classes in it against a single instance and removes the race instead
/// of working around its symptom.
/// </summary>
[CollectionDefinition(Name)]
public class AuthApiCollection : ICollectionFixture<AuthApiFactory>
{
    public const string Name = "AuthApi";
}

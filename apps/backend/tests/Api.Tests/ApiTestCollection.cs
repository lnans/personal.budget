namespace Api.Tests;

[CollectionDefinition(Name)]
public sealed class ApiTestCollection : ICollectionFixture<ApiTestFixture>
{
    public const string Name = nameof(ApiTestCollection);
}

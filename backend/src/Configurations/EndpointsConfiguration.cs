namespace Personal.Budget.Api.Configurations;

internal interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder endpoints);
}

internal static class EndpointsExtensions
{
    public static void UseApiEndpoints(this WebApplication app)
    {
        var endPointsInterface = typeof(IEndpoint);
        var endPointsClasses = typeof(Program)
            .Assembly.GetTypes()
            .Where(type => type.IsClass && endPointsInterface.IsAssignableFrom(type));

        foreach (var endPointsClass in endPointsClasses)
        {
            var instance = (IEndpoint)Activator.CreateInstance(endPointsClass)!;
            instance.MapEndpoint(app);
        }
    }
}

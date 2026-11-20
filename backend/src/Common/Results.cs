using Microsoft.AspNetCore.Http.HttpResults;

namespace Personal.Budget.App.Common;

internal static class Results
{
    extension<T>(T current)
        where T : class
    {
        public Created<T> ToCreated(string location) => TypedResults.Created(location, current);
    }

    extension(IReadOnlyList<Error> errors)
    {
        public ValidationProblem ToValidationProblem() =>
            TypedResults.ValidationProblem(
                errors
                    .GroupBy(e => e.Field ?? string.Empty)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray())
            );
    }
}

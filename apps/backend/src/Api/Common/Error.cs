using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Common;

internal enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
}

internal readonly record struct Error(
    ErrorType Type,
    string Code,
    string Description,
    string? Field = null
)
{
    public static Error Failure(string code, string description) =>
        new(ErrorType.Failure, code, description);

    public static Error Validation(string code, string description) =>
        new(ErrorType.Validation, code, description);

    public static Error NotFound(string code, string description) =>
        new(ErrorType.NotFound, code, description);

    public static Error Conflict(string code, string description) =>
        new(ErrorType.Conflict, code, description);

    public static Error Unauthorized(string code, string description) =>
        new(ErrorType.Unauthorized, code, description);
}

internal static class ErrorExtensions
{
    extension(ErrorType type)
    {
        private int ToStatusCode() =>
            type switch
            {
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
                _ => StatusCodes.Status500InternalServerError,
            };
    }

    extension(Error error)
    {
        public Results<ValidationProblem, ProblemHttpResult> ToResult() =>
            ((IReadOnlyList<Error>)[error]).ToResult();
    }

    extension(IReadOnlyList<Error> errors)
    {
        private ValidationProblem ToValidationProblem()
        {
            var byField = errors.GroupBy(e => e.Field ?? string.Empty).ToList();

            return TypedResults.ValidationProblem(
                errors: byField.ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.Description).ToArray()
                ),
                extensions: new Dictionary<string, object?>
                {
                    ["codes"] = byField.ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.Code).ToArray()
                    ),
                }
            );
        }

        public Results<ValidationProblem, ProblemHttpResult> ToResult()
        {
            if (errors is not [var first, ..])
            {
                throw new InvalidOperationException(
                    "Cannot build a result from an empty error list."
                );
            }

            if (first.Type is ErrorType.Validation)
            {
                return errors.ToValidationProblem();
            }

            return TypedResults.Problem(
                detail: first.Description,
                title: first.Code,
                statusCode: first.Type.ToStatusCode(),
                extensions: new Dictionary<string, object?> { ["code"] = first.Code }
            );
        }
    }
}

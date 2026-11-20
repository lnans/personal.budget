namespace Personal.Budget.App.Common;

internal enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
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

    public static Dictionary<string, string[]> ToProblemErrors(IReadOnlyList<Error> errors) =>
        errors
            .GroupBy(e => e.Field ?? string.Empty)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
}

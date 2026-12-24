using System.Text.RegularExpressions;

namespace Api.Common;

internal sealed class Validation
{
    private readonly List<Error> _errors = [];

    private Validation() { }

    public static Validation Begin() => new();

    public Validation Check<T>(T value, string field, Func<Rule<T>, Rule<T>> rules)
    {
        if (rules(new Rule<T>(value)).Error is { } error)
        {
            _errors.Add(error with { Field = field });
        }
        return this;
    }

    public Outcome<bool> Done() => _errors.Count == 0 ? true : _errors;
}

internal enum RuleKind
{
    Custom,
    MinLength,
    MaxLength,
    Pattern,
}

internal readonly record struct RuleDescriptor(RuleKind Kind, object? Value, string Code);

internal readonly record struct Rule<T>(
    T Value,
    Error? Error = null,
    List<RuleDescriptor>? Descriptors = null
)
{
    public Rule<T> Must(
        Func<T, bool> predicate,
        Error error,
        RuleKind kind = RuleKind.Custom,
        object? value = null
    )
    {
        if (Descriptors is not null)
        {
            Descriptors.Add(new RuleDescriptor(kind, value, error.Code));
            return this;
        }

        return Error is null && !predicate(Value) ? this with { Error = error } : this;
    }

    public static IReadOnlyList<RuleDescriptor> Describe(Func<Rule<T>, Rule<T>> rules)
    {
        var descriptors = new List<RuleDescriptor>();
        rules(new Rule<T>(default!, Descriptors: descriptors));
        return descriptors;
    }
}

internal static class StringRules
{
    extension(Rule<string> r)
    {
        public Rule<string> NotEmpty(Error error) =>
            r.Must(v => !string.IsNullOrWhiteSpace(v), error, RuleKind.MinLength, 1);

        public Rule<string> MinLength(int min, Error error) =>
            r.Must(v => v is not null && v.Length >= min, error, RuleKind.MinLength, min);

        public Rule<string> MaxLength(int max, Error error) =>
            r.Must(v => v is null || v.Length <= max, error, RuleKind.MaxLength, max);

        public Rule<string> Matches(Regex regex, Error error) =>
            r.Must(
                v => !string.IsNullOrWhiteSpace(v) && regex.IsMatch(v),
                error,
                RuleKind.Pattern,
                regex.ToString()
            );
    }
}

[AttributeUsage(AttributeTargets.Property)]
internal sealed class ValidatedByAttribute<TEntity>(string rule) : Attribute, IValidatedBy
{
    public Type Entity => typeof(TEntity);
    public string Rule { get; } = rule;
}

internal interface IValidatedBy
{
    Type Entity { get; }
    string Rule { get; }
}

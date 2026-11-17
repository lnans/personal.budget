using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Personal.Budget.Api.Common;

internal readonly union Outcome<T>(T, IReadOnlyList<Error>)
    where T : notnull
{
    public bool IsFailure(
        [NotNullWhen(true)] out IReadOnlyList<Error>? errors,
        [NotNullWhen(false)] out T? value
    )
    {
        switch (Value)
        {
            case IReadOnlyList<Error> e:
                errors = e;
                value = default;
                return true;
            case T v:
                errors = null;
                value = v;
                return false;
            default:
                throw new UnreachableException("Outcome was not initialized.");
        }
    }
}

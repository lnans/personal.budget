using Microsoft.AspNetCore.Http.HttpResults;

namespace Personal.Budget.Api.Common;

internal union Outcome<T>(T, IReadOnlyList<Error>)
    where T : notnull;

internal static class OutcomeExtensions
{
    extension<T>(Outcome<T> current)
        where T : notnull
    {
        public async Task<Results<TOk, TError>> MatchAsync<TOk, TError>(
            Func<T, Task<TOk>> onSuccess,
            Func<IReadOnlyList<Error>, TError> onError
        )
            where TOk : IResult
            where TError : IResult =>
            current switch
            {
                T value => await onSuccess(value),
                IReadOnlyList<Error> errors => onError(errors),
            };
    }
}

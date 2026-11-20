using Microsoft.AspNetCore.Http.HttpResults;

namespace Personal.Budget.App.Common;

internal union Outcome<T>(T, IReadOnlyList<Error>);

internal static class OutcomeExtensions
{
    extension<T>(Outcome<T> current)
        where T : notnull
    {
        public Outcome<T> ThenApply(Action<T> f)
        {
            if (current is T value)
            {
                f(value);
            }

            return current;
        }

        public async Task<Outcome<T>> ThenApplyAsync(Func<T, Task> f)
        {
            if (current is T value)
            {
                await f(value);
            }

            return current;
        }

        public Outcome<TOut> Map<TOut>(Func<T, TOut> f)
            where TOut : notnull =>
            current switch
            {
                T value => f(value),
                IReadOnlyList<Error> errors => errors,
            };

        public Results<TOk, TError> Match<TOk, TError>(
            Func<T, TOk> onSuccess,
            Func<IReadOnlyList<Error>, TError> onError
        )
            where TOk : IResult
            where TError : IResult =>
            current switch
            {
                T value => onSuccess(value),
                IReadOnlyList<Error> errors => onError(errors),
            };
    }

    extension<T>(Task<Outcome<T>> current)
        where T : notnull
    {
        public async Task<Outcome<TOut>> Map<TOut>(Func<T, TOut> f)
            where TOut : notnull => (await current).Map(f);

        public async Task<Results<TOk, TError>> Match<TOk, TError>(
            Func<T, TOk> onSuccess,
            Func<IReadOnlyList<Error>, TError> onError
        )
            where TOk : IResult
            where TError : IResult => (await current).Match(onSuccess, onError);
    }
}

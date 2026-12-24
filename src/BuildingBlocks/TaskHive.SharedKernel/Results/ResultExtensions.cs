namespace TaskHive.SharedKernel.Results;

public static class ResultExtensions
{
    public static Result OnSuccess(this Result result, Action action)
    {
        if (result.IsSuccess)
        {
            action();
        }

        return result;
    }

    public static Result OnSuccess(this Result result, Func<Result> next) => result.IsSuccess ? next() : result;

    public static Result OnSuccessIf(this Result result, bool condition, Func<Result> next) =>
        result.IsSuccess && condition ? next() : result;

    public static Task<Result> OnSuccessIfAsync(this Result result, bool condition, Func<Task<Result>> next) =>
        result.IsSuccess && condition ? next() : Task.FromResult(result);

    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<TOut> map) =>
        result.IsSuccess ? map() : result.Error!;

    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<Result<TOut>> next) =>
        result.IsSuccess ? next() : result.Error!;

    public static async Task<Result> OnSuccessAsync(this Result result, Func<Task> action)
    {
        if (result.IsSuccess)
        {
            await action();
        }

        return result;
    }

    public static Result<T> OnSuccess<T>(this Result<T> result, Action<T> action)
    {
        if (result.IsSuccess)
        {
            action(result.Value);
        }

        return result;
    }

    public static Result OnSuccess<T>(this Result<T> result, Func<T, Result> next) =>
        result.IsSuccess ? next(result.Value) : result.Error!;

    public static Result<TOut> OnSuccess<T, TOut>(this Result<T> result, Func<T, TOut> map) =>
        result.IsSuccess ? map(result.Value) : result.Error!;

    public static Result<TOut> OnSuccess<T, TOut>(this Result<T> result, Func<T, Result<TOut>> next) =>
        result.IsSuccess ? next(result.Value) : result.Error!;

    public static async Task<Result<T>> OnSuccessAsync<T>(this Result<T> result, Func<T, Task> action)
    {
        if (result.IsSuccess)
        {
            await action(result.Value);
        }

        return result;
    }
}

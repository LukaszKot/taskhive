namespace TaskHive.SharedKernel.Results;

public static class ResultExtensions
{
    public static Result OnSuccess(this Result result, Action action) => throw new NotImplementedException();

    public static Result OnSuccess(this Result result, Func<Result> next) => throw new NotImplementedException();

    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<TOut> map) => throw new NotImplementedException();

    public static Result<TOut> OnSuccess<TOut>(this Result result, Func<Result<TOut>> next) =>
        throw new NotImplementedException();

    public static Task<Result> OnSuccessAsync(this Result result, Func<Task> action) => throw new NotImplementedException();

    public static Result<T> OnSuccess<T>(this Result<T> result, Action<T> action) => throw new NotImplementedException();

    public static Result OnSuccess<T>(this Result<T> result, Func<T, Result> next) => throw new NotImplementedException();

    public static Result<TOut> OnSuccess<T, TOut>(this Result<T> result, Func<T, TOut> map) =>
        throw new NotImplementedException();

    public static Result<TOut> OnSuccess<T, TOut>(this Result<T> result, Func<T, Result<TOut>> next) =>
        throw new NotImplementedException();

    public static Task<Result<T>> OnSuccessAsync<T>(this Result<T> result, Func<T, Task> action) =>
        throw new NotImplementedException();
}

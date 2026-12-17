namespace TaskHive.SharedKernel.Results;

public sealed class Result
{
    private static readonly Result SuccessResult = new(null);

    private Result(Error? error)
    {
        Error = error;
    }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => SuccessResult;

    public static Result Failure(Error error) => new(error);

    public static Result Combine(params Result[] results)
    {
        var errors = results.Where(r => !r.IsSuccess).Select(r => r.Error!).ToList();

        return errors switch
        {
            [] => Success(),
            [var error] => error,
            [var first, ..] => new Error(first.Type, string.Join(" ", errors.Select(e => e.Description))),
        };
    }

    public static implicit operator Result(Error error) => Failure(error);
}

public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, Error? error)
    {
        _value = value;
        Error = error;
    }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"A failed result has no value: {Error!.Description}");

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(Error error) => new(default, error);

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure(error);

    public static implicit operator Result(Result<T> result) => result.IsSuccess ? Result.Success() : result.Error!;
}

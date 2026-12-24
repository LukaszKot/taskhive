using TaskHive.SharedKernel.Results;

namespace TaskHive.SharedKernel.UnitTests;

public class ResultTests
{
    private static readonly Error NameError = Error.Validation("The name is too long.");

    private static readonly Error EmojiError = Error.Validation("The emoji is not one symbol.");

    [Fact]
    public void Combining_successes_succeeds()
    {
        var combined = Result.Combine(Result.Success(), Result<int>.Success(1), Result.Success());

        Assert.True(combined.IsSuccess);
    }

    [Fact]
    public void Combining_one_failure_returns_that_error()
    {
        var combined = Result.Combine(Result.Success(), NameError, Result<int>.Success(1));

        Assert.Same(NameError, combined.Error);
    }

    [Fact]
    public void Combining_several_failures_returns_every_message()
    {
        var combined = Result.Combine(NameError, Result.Success(), Result<int>.Failure(EmojiError));

        Assert.Equal(ErrorType.Validation, combined.Error?.Type);
        Assert.Equal("The name is too long. The emoji is not one symbol.", combined.Error?.Description);
    }

    [Fact]
    public void Several_failures_of_different_kinds_take_the_first_kind()
    {
        var combined = Result.Combine(Error.Forbidden("Not allowed."), NameError);

        Assert.Equal(ErrorType.Forbidden, combined.Error?.Type);
    }

    [Fact]
    public void A_typed_result_converts_to_an_untyped_one()
    {
        Result success = Result<int>.Success(1);
        Result failure = Result<int>.Failure(NameError);

        Assert.True(success.IsSuccess);
        Assert.Same(NameError, failure.Error);
    }

    [Fact]
    public void On_success_runs_the_action_and_keeps_the_result()
    {
        var calls = 0;

        var result = Result.Success().OnSuccess(() => calls++);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void On_failure_nothing_runs_and_the_error_carries_through()
    {
        var calls = 0;

        var tapped = Result.Failure(NameError).OnSuccess(() => { calls++; });
        var mapped = Result.Failure(NameError).OnSuccess(() => ++calls);
        var bound = Result<int>.Failure(NameError).OnSuccess(value => Result<string>.Success($"{value}"));

        Assert.Equal(0, calls);
        Assert.Same(NameError, tapped.Error);
        Assert.Same(NameError, mapped.Error);
        Assert.Same(NameError, bound.Error);
    }

    [Fact]
    public void On_success_maps_to_a_value()
    {
        var result = Result.Success().OnSuccess(() => 42).OnSuccess(value => $"#{value}");

        Assert.Equal("#42", result.Value);
    }

    [Fact]
    public void On_success_chains_a_step_that_can_fail()
    {
        var failed = Result<int>.Success(1).OnSuccess(_ => Result<string>.Failure(EmojiError));
        var untyped = Result<int>.Success(1).OnSuccess(_ => Result.Failure(EmojiError));
        var fromUntyped = Result.Success().OnSuccess(() => Result.Failure(NameError));

        Assert.Same(EmojiError, failed.Error);
        Assert.Same(EmojiError, untyped.Error);
        Assert.Same(NameError, fromUntyped.Error);
    }

    [Fact]
    public void On_success_if_runs_the_step_when_the_condition_holds()
    {
        var calls = 0;

        var succeeded = Result.Success().OnSuccessIf(true, () => { calls++; return Result.Success(); });
        var failed = Result.Success().OnSuccessIf(true, () => Result.Failure(EmojiError));

        Assert.Equal(1, calls);
        Assert.True(succeeded.IsSuccess);
        Assert.Same(EmojiError, failed.Error);
    }

    [Fact]
    public void On_success_if_skips_the_step_when_the_condition_fails()
    {
        var calls = 0;

        var result = Result.Success().OnSuccessIf(false, () => { calls++; return Result.Failure(EmojiError); });

        Assert.Equal(0, calls);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void On_success_if_runs_nothing_after_a_failure()
    {
        var calls = 0;

        var result = Result.Failure(NameError).OnSuccessIf(true, () => { calls++; return Result.Success(); });

        Assert.Equal(0, calls);
        Assert.Same(NameError, result.Error);
    }

    [Fact]
    public async Task An_async_step_with_a_condition_runs_only_when_it_holds_after_a_success()
    {
        var calls = 0;
        Task<Result> Fail()
        {
            calls++;

            return Task.FromResult(Result.Failure(EmojiError));
        }

        var ran = await Result.Success().OnSuccessIfAsync(true, Fail);
        var skipped = await Result.Success().OnSuccessIfAsync(false, Fail);
        var failedBefore = await Result.Failure(NameError).OnSuccessIfAsync(true, Fail);

        Assert.Equal(1, calls);
        Assert.Same(EmojiError, ran.Error);
        Assert.True(skipped.IsSuccess);
        Assert.Same(NameError, failedBefore.Error);
    }

    [Fact]
    public void A_typed_tap_sees_the_value_and_keeps_it()
    {
        var seen = 0;

        var result = Result<int>.Success(7).OnSuccess(value => { seen = value; });

        Assert.Equal(7, seen);
        Assert.Equal(7, result.Value);
    }

    [Fact]
    public async Task An_async_step_runs_only_on_success()
    {
        var calls = 0;

        var succeeded = await Result.Success().OnSuccessAsync(() => Task.Run(() => calls++));
        var failed = await Result.Failure(NameError).OnSuccessAsync(() => Task.Run(() => calls++));
        var typed = await Result<int>.Success(3).OnSuccessAsync(value => Task.Run(() => calls += value));

        Assert.Equal(4, calls);
        Assert.True(succeeded.IsSuccess);
        Assert.Same(NameError, failed.Error);
        Assert.Equal(3, typed.Value);
    }
}

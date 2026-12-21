namespace TaskHive.Persistence;

public interface IInbox<TContext>
{
    Task HandleOnceAsync(
        string messageId,
        string handler,
        Func<IServiceProvider, CancellationToken, Task> handle,
        CancellationToken cancellationToken);
}

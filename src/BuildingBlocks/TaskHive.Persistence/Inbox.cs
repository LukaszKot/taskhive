using Microsoft.Extensions.DependencyInjection;

namespace TaskHive.Persistence;

public sealed class Inbox<TContext>(IServiceScopeFactory scopes, TimeProvider timeProvider) : IInbox<TContext>
    where TContext : SpaceScopedDbContext
{
    public Task HandleOnceAsync(
        string messageId,
        string handler,
        Func<IServiceProvider, CancellationToken, Task> handle,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{scopes}{timeProvider}");
}

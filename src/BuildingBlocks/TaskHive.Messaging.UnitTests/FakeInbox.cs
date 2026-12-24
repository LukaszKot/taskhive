using Microsoft.Extensions.DependencyInjection;

using TaskHive.Persistence;

namespace TaskHive.Messaging.UnitTests;

public sealed class FakeInbox(IServiceScopeFactory scopes) : IInbox<TestDbContext>
{
    public HashSet<(string MessageId, string Handler)> Handled { get; } = [];

    public async Task HandleOnceAsync(
        string messageId,
        string handler,
        Func<IServiceProvider, CancellationToken, Task> handle,
        CancellationToken cancellationToken)
    {
        if (Handled.Contains((messageId, handler)))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        await handle(scope.ServiceProvider, cancellationToken);
        Handled.Add((messageId, handler));
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.IntegrationTests.Sync;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.IntegrationTests.Outbox;

public class DomainEventTests(SyncDatabaseFixture fixture) : IClassFixture<SyncDatabaseFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_event_raised_by_an_aggregate_is_written_to_the_outbox_once()
    {
        var order = new TestOrder(Guid.NewGuid());
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            context.Orders.Add(order);
            order.Ship();
            await context.SaveChangesAsync(Token);
            order.Recount();
            await context.SaveChangesAsync(Token);
        }

        var message = Assert.Single(await MessagesAsync(order.Id));
        Assert.Equal(nameof(TestOrderSent), message.Type);
        Assert.Equal(fixture.Clock.Now, message.PublishAt);
    }

    [Fact]
    public async Task An_event_of_a_change_that_fails_to_save_is_not_written()
    {
        var id = Guid.NewGuid();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            context.Orders.Add(new TestOrder(id));
            await context.SaveChangesAsync(Token);
        }

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            var duplicate = new TestOrder(id);
            context.Orders.Add(duplicate);
            duplicate.Ship();

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Token));
        }

        Assert.Empty(await MessagesAsync(id));
    }

    private async Task<List<OutboxMessage>> MessagesAsync(Guid orderId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();

        return await context.Set<OutboxMessage>().Where(message => message.Payload.Contains(orderId.ToString())).ToListAsync(Token);
    }
}

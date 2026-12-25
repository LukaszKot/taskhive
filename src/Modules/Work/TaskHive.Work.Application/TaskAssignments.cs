using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application;

public sealed class TaskAssignments(IWorkDbContext db)
{
    public async Task<IReadOnlyList<TaskItem>> ActiveTasksOfAsync(UserProfileId person, CancellationToken cancellationToken)
    {
        await db.Tasks.Where(t => t.AssigneeId == person && t.Status == TaskState.Active).LoadAsync(cancellationToken);

        return [.. db.Tasks.Local.Where(t => t.AssigneeId == person && t.Status == TaskState.Active && !t.IsDeleted)];
    }

    public async Task PassOnAsync(
        ProjectId projectId,
        UserProfileId from,
        UserProfileId to,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var task in (await ActiveTasksOfAsync(from, cancellationToken)).Where(t => t.ProjectId == projectId))
        {
            task.PassTo(to, now);
        }
    }
}

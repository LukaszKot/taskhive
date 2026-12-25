using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class TaskIdConverter()
    : ValueConverter<TaskId, Guid>(id => id.Value, value => new TaskId(value));

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class TaskStateConverter()
    : ValueConverter<TaskState, string>(stored => stored.Value, value => TaskState.Create(value).Value);

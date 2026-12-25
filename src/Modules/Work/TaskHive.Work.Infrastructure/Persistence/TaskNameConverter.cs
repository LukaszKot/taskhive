using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class TaskNameConverter()
    : ValueConverter<TaskName, string>(stored => stored.Value, value => TaskName.Create(value).Value);

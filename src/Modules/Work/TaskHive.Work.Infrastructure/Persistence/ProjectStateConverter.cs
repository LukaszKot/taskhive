using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectStateConverter()
    : ValueConverter<ProjectState, string>(stored => stored.Value, value => ProjectState.Create(value).Value);

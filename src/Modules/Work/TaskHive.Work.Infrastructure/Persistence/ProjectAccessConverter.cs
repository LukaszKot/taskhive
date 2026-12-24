using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectAccessConverter()
    : ValueConverter<ProjectAccess, string>(stored => stored.Value, value => ProjectAccess.Create(value).Value);

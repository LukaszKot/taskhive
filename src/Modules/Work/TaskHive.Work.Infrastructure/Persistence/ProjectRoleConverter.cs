using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectRoleConverter()
    : ValueConverter<ProjectRole, string>(stored => stored.Value, value => ProjectRole.Create(value).Value);

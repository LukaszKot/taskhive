using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectIdConverter()
    : ValueConverter<ProjectId, Guid>(id => id.Value, value => new ProjectId(value));

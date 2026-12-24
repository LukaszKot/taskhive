using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectMemberIdConverter()
    : ValueConverter<ProjectMemberId, Guid>(id => id.Value, value => new ProjectMemberId(value));

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectPreferenceIdConverter()
    : ValueConverter<ProjectPreferenceId, Guid>(id => id.Value, value => new ProjectPreferenceId(value));

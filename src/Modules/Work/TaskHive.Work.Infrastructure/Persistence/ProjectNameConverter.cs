using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectNameConverter()
    : ValueConverter<ProjectName, string>(stored => stored.Value, value => ProjectName.Create(value).Value);

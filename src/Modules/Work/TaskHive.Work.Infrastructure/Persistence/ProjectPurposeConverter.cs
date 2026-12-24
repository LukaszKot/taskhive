using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

internal sealed class ProjectPurposeConverter()
    : ValueConverter<ProjectPurpose, string>(stored => stored.Value, value => ProjectPurpose.Create(value).Value!);

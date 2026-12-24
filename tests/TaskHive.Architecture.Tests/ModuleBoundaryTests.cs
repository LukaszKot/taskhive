using System.Reflection;

using NetArchTest.Rules;

namespace TaskHive.Architecture.Tests;

// Module projects are named TaskHive.<Module>.<Layer>, and their namespaces follow the project names.
// Every module project must be referenced by this test project so that it lands in the output directory.
public class ModuleBoundaryTests
{
    private const string SharedKernel = "TaskHive.SharedKernel";
    private const string Sync = "TaskHive.Sync";
    private const string Messaging = "TaskHive.Messaging";
    private static readonly string[] Layers = ["Domain", "ReadModels", "Application", "Infrastructure", "Contracts"];

    private static readonly string[] TaskHiveAssemblies = Directory
        .GetFiles(AppContext.BaseDirectory, "TaskHive.*.dll")
        .Select(Path.GetFileNameWithoutExtension)
        .OfType<string>()
        .ToArray();

    private static readonly string[] ModuleAssemblies = TaskHiveAssemblies
        .Where(name => name.Split('.') is [_, _, var layer] && Layers.Contains(layer))
        .ToArray();

    public static TheoryData<string> Modules => new(ModuleAssemblies.Select(ModuleOf).Distinct());

    [Fact]
    public void Module_assemblies_are_discovered() => Assert.NotEmpty(ModuleAssemblies);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_depends_only_on_SharedKernel(string module)
    {
        var domain = $"TaskHive.{module}.Domain";

        AssertNoDependency(domain, TaskHiveAssemblies.Except([domain, SharedKernel]));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void ReadModels_depend_on_neither_Application_Infrastructure_nor_Contracts(string module)
    {
        var readModels = $"TaskHive.{module}.ReadModels";
        if (!ModuleAssemblies.Contains(readModels))
        {
            return;
        }

        AssertNoDependency(
            readModels,
            [$"TaskHive.{module}.Application", $"TaskHive.{module}.Infrastructure", $"TaskHive.{module}.Contracts"]);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_depend_on_Infrastructure(string module) =>
        AssertNoDependency($"TaskHive.{module}.Application", [$"TaskHive.{module}.Infrastructure"]);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Modules_reference_each_other_only_through_Contracts(string module)
    {
        var otherModulesInternals = ModuleAssemblies
            .Where(name => ModuleOf(name) != module && !name.EndsWith(".Contracts", StringComparison.Ordinal));

        foreach (var assembly in ModuleAssemblies.Where(name => ModuleOf(name) == module))
        {
            AssertNoDependency(assembly, otherModulesInternals);
        }
    }

    [Fact]
    public void SharedKernel_depends_on_no_module() =>
        AssertNoDependency(SharedKernel, TaskHiveAssemblies.Except([SharedKernel]));

    [Fact]
    public void Sync_depends_on_no_module() =>
        AssertNoDependency(Sync, ModuleAssemblies);

    [Fact]
    public void Messaging_depends_on_no_module() =>
        AssertNoDependency(Messaging, ModuleAssemblies);

    private static string ModuleOf(string assemblyName) => assemblyName.Split('.')[1];

    private static void AssertNoDependency(string assemblyName, IEnumerable<string> forbidden)
    {
        var forbiddenNamespaces = forbidden.ToArray();
        if (forbiddenNamespaces.Length == 0)
        {
            return;
        }

        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenNamespaces)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Types in {assemblyName} depend on forbidden namespaces: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}

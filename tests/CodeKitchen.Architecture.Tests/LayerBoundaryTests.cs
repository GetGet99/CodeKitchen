using System.Reflection;
using System.Text.RegularExpressions;
using CodeKitchen.Application;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Git;
using CodeKitchen.Hosting;
using CodeKitchen.Platform;
using CodeKitchen.Storage.Sqlite;
using Xunit;

namespace CodeKitchen.Architecture.Tests;

public class LayerBoundaryTests
{
    private static string?[] ReferencedAssemblies(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name).ToArray();

    [Fact]
    public void Contracts_HasNoProjectReferences()
    {
        var references = ReferencedAssemblies(typeof(Result).Assembly);
        Assert.DoesNotContain(references, name => name is not null && name.StartsWith("CodeKitchen", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name == "Microsoft.Data.Sqlite");
    }

    [Fact]
    public void Application_DoesNotReferenceAdaptersOrUi()
    {
        var references = ReferencedAssemblies(typeof(CodeKitchen.Application.DependencyInjection).Assembly);
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Storage.Sqlite");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Git");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Platform");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Hosting");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.FE");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Agents");
    }

    [Fact]
    public void Application_DoesNotReferenceSqliteOrProcess()
    {
        var references = ReferencedAssemblies(typeof(CodeKitchen.Application.DependencyInjection).Assembly);
        Assert.DoesNotContain(references, name => name == "Microsoft.Data.Sqlite");
        Assert.DoesNotContain(references, name => name == "System.Diagnostics.Process");
    }

    [Fact]
    public void Storage_ReferencesOnlyApplicationAndContracts()
    {
        var references = ReferencedAssemblies(typeof(SqliteUnitOfWorkFactory).Assembly);
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Git");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Platform");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Hosting");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.FE");
    }

    [Fact]
    public void Git_ReferencesOnlyApplicationAndContracts()
    {
        var references = ReferencedAssemblies(typeof(GitProbe).Assembly);
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Storage.Sqlite");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Platform");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Hosting");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.FE");
    }

    [Fact]
    public void Platform_ReferencesOnlyApplicationAndContracts()
    {
        var references = ReferencedAssemblies(typeof(CodeKitchen.Platform.ProcessRunner).Assembly);
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Storage.Sqlite");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Git");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.Hosting");
        Assert.DoesNotContain(references, name => name == "CodeKitchen.FE");
    }

    [Fact]
    public void Hosting_IsTheOnlyCompositionRootAmongTheseProjects()
    {
        // Hosting may reference all adapters; adapters must never reference Hosting.
        var hostingRefs = ReferencedAssemblies(typeof(CodeKitchenRuntime).Assembly);
        Assert.Contains("CodeKitchen.Storage.Sqlite", hostingRefs);
        Assert.Contains("CodeKitchen.Git", hostingRefs);
        Assert.Contains("CodeKitchen.Platform", hostingRefs);
        Assert.Contains("CodeKitchen.Application", hostingRefs);
        Assert.Contains("CodeKitchen.Contracts", hostingRefs);
    }

    [Fact]
    public void FeatureProject_ReferencesOnlyContractsAndHosting()
    {
        var project = ReadProjectFile("CodeKitchen.FE/CodeKitchen.FE.csproj");
        var references = ExtractProjectReferences(project);
        Assert.Equal(4, references.Count);
        Assert.Contains("CodeKitchen.Contracts", references);
        Assert.Contains("CodeKitchen.Hosting", references);
        Assert.Contains("UnoTerminal.Contracts", references);
        Assert.Contains("UnoTerminal.FE", references);
    }

    [Fact]
    public void FeatureProject_DoesNotReferenceSqliteOrProcessPackages()
    {
        var project = ReadProjectFile("CodeKitchen.FE/CodeKitchen.FE.csproj");
        Assert.DoesNotContain("Microsoft.Data.Sqlite", project, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.Extensions.DependencyInjection", project, StringComparison.Ordinal);
    }

    private static string ReadProjectFile(string relative)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CodeKitchen.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, relative));
    }

    private static List<string> ExtractProjectReferences(string project)
    {
        var references = new List<string>();
        foreach (Match match in Regex.Matches(project, @"<ProjectReference\s+Include=""([^""]+)"""))
        {
            var include = match.Groups[1].Value.Replace('\\', '/');
            references.Add(Path.GetFileNameWithoutExtension(include));
        }

        return references;
    }
}

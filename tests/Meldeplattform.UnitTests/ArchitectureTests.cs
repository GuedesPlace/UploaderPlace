using System.Xml.Linq;

namespace Meldeplattform.UnitTests;

public sealed class ArchitectureTests
{
    [Fact]
    public void Domain_must_not_reference_other_project_layers()
    {
        var references = GetProjectReferences("Meldeplattform.Domain");

        Assert.Empty(references);
    }

    [Fact]
    public void Application_must_reference_only_domain()
    {
        var references = GetProjectReferences("Meldeplattform.Application");

        Assert.Equal(
            ["Meldeplattform.Domain.csproj"],
            references);
    }

    [Fact]
    public void Infrastructure_must_not_reference_web()
    {
        var references = GetProjectReferences("Meldeplattform.Infrastructure");

        Assert.Equal(
            ["Meldeplattform.Application.csproj", "Meldeplattform.Domain.csproj"],
            references);
    }

    [Fact]
    public void Web_must_compose_infrastructure_and_application()
    {
        var references = GetProjectReferences("Meldeplattform.Web");

        Assert.Equal(
            ["Meldeplattform.Application.csproj", "Meldeplattform.Domain.csproj", "Meldeplattform.Infrastructure.csproj"],
            references);
    }

    private static IReadOnlyCollection<string> GetProjectReferences(string projectName)
    {
        var repositoryRoot = FindRepositoryRoot(AppContext.BaseDirectory);
        var projectFile = Path.Combine(
            repositoryRoot,
            "src",
            projectName,
            $"{projectName}.csproj");
        var document = XDocument.Load(projectFile);

        return document
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")?.Value)
            .Where(reference => reference is not null)
            .Select(reference => Path.GetFileName(reference!.Replace('\\', '/')))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(reference => reference, StringComparer.Ordinal)
            .ToArray();
    }

    private static string FindRepositoryRoot(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Meldeplattform.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate Meldeplattform.slnx from the test output directory.");
    }
}

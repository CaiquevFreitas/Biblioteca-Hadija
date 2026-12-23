namespace BibliotecaHadija.Infrastructure.Tests;

public class ProjectDependencyTests
{
    [Fact]
    public void InfrastructureDependsOnApplicationAndDomain() =>
        ProjectDependencies.AssertReferences("Infrastructure", "Application", "Domain");
}

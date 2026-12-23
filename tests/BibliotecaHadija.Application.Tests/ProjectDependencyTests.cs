namespace BibliotecaHadija.Application.Tests;

public class ProjectDependencyTests
{
    [Fact]
    public void ApplicationDependsOnlyOnDomain() =>
        ProjectDependencies.AssertReferences("Application", "Domain");

    [Fact]
    public void PresentationUsesApplicationAndInfrastructureForComposition() =>
        ProjectDependencies.AssertReferences("Presentation", "Application", "Infrastructure");
}

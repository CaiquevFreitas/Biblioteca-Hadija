namespace BibliotecaHadija.Domain.Tests;

public class ProjectDependencyTests
{
    [Fact]
    public void DomainIsIndependent() =>
        ProjectDependencies.AssertReferences("Domain");
}

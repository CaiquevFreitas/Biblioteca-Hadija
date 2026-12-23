using System.Xml.Linq;

namespace BibliotecaHadija;

internal static class ProjectDependencies
{
    public static void AssertReferences(string layer, params string[] allowedLayers)
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Projects", $"BibliotecaHadija.{layer}.csproj");
        var project = XDocument.Load(file);
        var references = project.Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value))
            .Order(StringComparer.Ordinal);

        Assert.Equal(allowedLayers.Select(name => $"BibliotecaHadija.{name}"), references);

        if (layer != "Presentation")
        {
            Assert.Empty(project.Descendants("UseWPF"));
            Assert.DoesNotContain(project.Descendants("TargetFramework"),
                framework => framework.Value.Contains("-windows", StringComparison.OrdinalIgnoreCase));
        }
    }
}

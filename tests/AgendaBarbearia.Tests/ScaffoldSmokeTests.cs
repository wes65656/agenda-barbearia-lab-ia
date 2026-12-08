using System.Reflection;

namespace AgendaBarbearia.Tests;

public class ScaffoldSmokeTests
{
    [Theory]
    [InlineData("AgendaBarbearia.Web")]
    [InlineData("AgendaBarbearia.Catalogo")]
    [InlineData("AgendaBarbearia.Agenda")]
    [InlineData("AgendaBarbearia.Acesso")]
    public void ScaffoldedProjectAssemblyCanBeLoaded(string assemblyName)
    {
        var assembly = Assembly.Load(new AssemblyName(assemblyName));

        Assert.Equal(assemblyName, assembly.GetName().Name);
    }
}

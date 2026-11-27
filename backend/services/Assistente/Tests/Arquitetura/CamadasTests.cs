using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace GestaoRestaurante.Assistente.Tests.Arquitetura;

public class CamadasTests
{
    private const string Prefixo = "GestaoRestaurante.Assistente";

    private static Assembly Carregar(string camada) => Assembly.Load($"{Prefixo}.{camada}");

    private static void Conferir(TestResult resultado) =>
        Assert.True(resultado.IsSuccessful,
            "Quebraram a regra: " + string.Join(", ", resultado.FailingTypeNames ?? []));

    [Fact]
    public void Application_NaoDeveDependerDaInfrastructure() =>
        Conferir(Types.InAssembly(Carregar("Application")).ShouldNot().HaveDependencyOn($"{Prefixo}.Infrastructure").GetResult());

    [Fact]
    public void Contracts_NaoDeveDependerDoApplication() =>
        Conferir(Types.InAssembly(Carregar("Contracts")).ShouldNot().HaveDependencyOn($"{Prefixo}.Application").GetResult());
}

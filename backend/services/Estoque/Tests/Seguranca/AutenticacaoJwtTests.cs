using System.Security.Claims;
using System.Text;
using GestaoRestaurante.Core.Seguranca;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GestaoRestaurante.Tests.Seguranca;

public class AutenticacaoJwtTests
{
    private const string Segredo = "segredo-usado-so-nos-testes-com-mais-de-32-bytes";
    private const string Emissor = "EmissorDeTeste";
    private const string Publico = "PublicoDeTeste";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SegredoAusente_NaoDeixaSubir_EDizOQueFalta(string? segredo)
    {
        var erro = Assert.Throws<InvalidOperationException>(() => CriarServicos(segredo));

        Assert.Contains("não está configurado", erro.Message);
        Assert.Contains("Jwt__Secret", erro.Message);
    }

    [Fact]
    public void SegredoCom31Bytes_NaoDeixaSubir_ENaoMostraOValor()
    {
        var segredoCurto = new string('x', 31);

        var erro = Assert.Throws<InvalidOperationException>(() => CriarServicos(segredoCurto));

        Assert.Contains("32 bytes", erro.Message);
        Assert.Contains("Jwt__Secret", erro.Message);
        Assert.DoesNotContain(segredoCurto, erro.Message);
    }

    [Theory]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
    [InlineData("çççççççççççççççç")]
    public void SegredoCom32Bytes_DeixaSubir(string segredo)
    {
        using var servicos = CriarServicos(segredo);

        Assert.NotNull(servicos);
    }

    [Fact]
    public async Task TokenCerto_EhAceito()
    {
        var resultado = await AutenticarAsync(CriarToken());

        Assert.True(resultado.Succeeded, resultado.Failure?.Message);
    }

    [Fact]
    public async Task TokenAlterado_EhRecusado()
    {
        var original = CriarToken().Split('.');
        var falso = CriarToken(role: "SuperAdmin").Split('.');

        var resultado = await AutenticarAsync($"{original[0]}.{falso[1]}.{original[2]}");

        Assert.False(resultado.Succeeded);
        Assert.IsAssignableFrom<SecurityTokenInvalidSignatureException>(resultado.Failure);
    }

    [Fact]
    public async Task TokenComAlgNone_EhRecusado()
    {
        var cabecalho = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var conteudo = CriarToken().Split('.')[1];

        var resultado = await AutenticarAsync($"{cabecalho}.{conteudo}.");

        Assert.False(resultado.Succeeded);
        Assert.NotNull(resultado.Failure);
    }

    [Fact]
    public async Task TokenComOutroAlgoritmo_EhRecusado_MesmoComOSegredoCerto()
    {
        var segredo = new string('x', 64);

        var resultado = await AutenticarAsync(
            CriarToken(segredo, algoritmo: SecurityAlgorithms.HmacSha512), segredo);

        Assert.False(resultado.Succeeded);
        Assert.NotNull(resultado.Failure);
    }

    [Theory]
    [InlineData(-10, true)]
    [InlineData(-60, false)]
    public async Task TokenVencido_SoPassaDentroDaFolgaDe30Segundos(int venceEmSegundos, bool aceito)
    {
        var resultado = await AutenticarAsync(CriarToken(venceEmSegundos: venceEmSegundos));

        Assert.Equal(aceito, resultado.Succeeded);
        if (!aceito)
            Assert.IsType<SecurityTokenExpiredException>(resultado.Failure);
    }

    private static ServiceProvider CriarServicos(string? segredo)
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = segredo,
                ["Jwt:Issuer"] = Emissor,
                ["Jwt:Audience"] = Publico
            })
            .Build();

        return new ServiceCollection()
            .AddLogging()
            .AddAutenticacaoJwt(configuracao)
            .BuildServiceProvider();
    }

    private static async Task<AuthenticateResult> AutenticarAsync(string token, string segredo = Segredo)
    {
        await using var servicos = CriarServicos(segredo);
        using var escopo = servicos.CreateScope();

        var contexto = new DefaultHttpContext { RequestServices = escopo.ServiceProvider };
        contexto.Request.Headers.Authorization = $"Bearer {token}";

        return await contexto.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
    }

    private static string CriarToken(
        string segredo = Segredo,
        string algoritmo = SecurityAlgorithms.HmacSha256,
        string role = "Funcionario",
        int venceEmSegundos = 900)
    {
        var agora = DateTime.UtcNow;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emissor,
            Audience = Publico,
            Subject = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)]),
            NotBefore = agora.AddHours(-1),
            IssuedAt = agora.AddHours(-1),
            Expires = agora.AddSeconds(venceEmSegundos),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(segredo)), algoritmo)
        });
    }
}

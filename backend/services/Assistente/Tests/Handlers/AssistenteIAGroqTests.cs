using System.Net;
using System.Text;
using System.Text.Json;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Assistente.Infrastructure.IA;
using Microsoft.Extensions.Logging.Abstractions;

namespace GestaoRestaurante.Assistente.Tests.Handlers;

public class AssistenteIAGroqTests
{
    private sealed class HandlerFalso(params (HttpStatusCode Status, string Corpo)[] respostas) : HttpMessageHandler
    {
        private int _proxima;
        public List<string> CorposEnviados { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CorposEnviados.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            var (status, corpo) = respostas[Math.Min(_proxima++, respostas.Length - 1)];
            return new HttpResponseMessage(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }

    private static AssistenteIAGroq Criar(HandlerFalso handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://groq.teste/v1/") },
            new GroqSettings { Modelo = "modelo-teste" },
            NullLogger<AssistenteIAGroq>.Instance);

    private static string RespostaTexto(string texto) =>
        """{"choices":[{"message":{"role":"assistant","content":""" + JsonSerializer.Serialize(texto) + "}}]}";

    private static string RespostaPedindo(string ferramenta, string argumentos) =>
        """{"choices":[{"message":{"role":"assistant","content":null,"tool_calls":[{"id":"call_1","type":"function","function":{"name":"""
        + JsonSerializer.Serialize(ferramenta) + ""","arguments":""" + JsonSerializer.Serialize(argumentos) + "}}]}}]}";

    [Fact]
    public async Task ResponderAsync_SemFerramenta_DeveDevolverOTexto()
    {
        var handler = new HandlerFalso((HttpStatusCode.OK, RespostaTexto(" Olá! ")));

        var resposta = await Criar(handler).ResponderAsync("instrucoes", "oi", [], CancellationToken.None);

        Assert.Equal("Olá!", resposta);
        Assert.Contains("\"model\":\"modelo-teste\"", handler.CorposEnviados[0]);
    }

    [Fact]
    public async Task ResponderAsync_QuandoAIAPedeFerramenta_DeveExecutarEMandarOResultadoDeVolta()
    {
        var handler = new HandlerFalso(
            (HttpStatusCode.OK, RespostaPedindo("contar", """{"x":2}""")),
            (HttpStatusCode.OK, RespostaTexto("São 4.")));

        string? argumentoRecebido = null;
        FerramentaAssistente contar = new("contar", "conta", """{"type":"object","properties":{}}""",
            (args, _) =>
            {
                argumentoRecebido = args.GetProperty("x").ToString();
                return Task.FromResult("""{"resultado":4}""");
            });

        var resposta = await Criar(handler).ResponderAsync("instrucoes", "quanto?", [contar], CancellationToken.None);

        Assert.Equal("São 4.", resposta);
        Assert.Equal("2", argumentoRecebido);
        Assert.Equal(2, handler.CorposEnviados.Count);
        Assert.Contains("\"role\":\"tool\"", handler.CorposEnviados[1]);
        Assert.Contains("\"tool_call_id\":\"call_1\"", handler.CorposEnviados[1]);
    }

    [Fact]
    public async Task ResponderAsync_QuandoAIAInsisteEmFerramentas_DeveParaNoLimiteDeRodadas()
    {
        var handler = new HandlerFalso((HttpStatusCode.OK, RespostaPedindo("contar", "{}")));
        FerramentaAssistente contar = new("contar", "conta", """{"type":"object","properties":{}}""",
            (_, _) => Task.FromResult("{}"));

        await Criar(handler).ResponderAsync("instrucoes", "quanto?", [contar], CancellationToken.None);

        Assert.Equal(AssistenteIAGroq.MaximoRodadas, handler.CorposEnviados.Count);
        Assert.DoesNotContain("\"tools\"", handler.CorposEnviados[^1]);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ResponderAsync_QuandoOGroqFalha_DeveDevolverMensagemAmigavel(HttpStatusCode status)
    {
        var handler = new HandlerFalso((status, """{"error":{"message":"falhou"}}"""));

        var resposta = await Criar(handler).ResponderAsync("instrucoes", "oi", [], CancellationToken.None);

        Assert.Equal(AssistenteIAGroq.MensagemIndisponivel, resposta);
    }
}

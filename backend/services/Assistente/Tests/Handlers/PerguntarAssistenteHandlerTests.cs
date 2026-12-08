using System.Text.Json;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Assistente.Application.UseCases.Assistente;
using GestaoRestaurante.Assistente.Application.Validators;
using GestaoRestaurante.Assistente.Infrastructure.IA;
using GestaoRestaurante.Core.Application.Abstractions;

namespace GestaoRestaurante.Assistente.Tests.Handlers;

public class PerguntarAssistenteHandlerTests
{
    private static readonly DateTime Agora = new(2026, 11, 27, 15, 0, 0, DateTimeKind.Utc);

    private sealed class RelogioFixo : IRelogio
    {
        public DateTime AgoraUtc => Agora;
    }

    private sealed class IAQueGuarda : IAssistenteIA
    {
        public string? Instrucoes { get; private set; }
        public string? PerguntaRecebida { get; private set; }
        public IReadOnlyList<FerramentaAssistente> Ferramentas { get; private set; } = [];

        public Task<string> ResponderAsync(string instrucoes, string pergunta, IReadOnlyList<FerramentaAssistente> ferramentas, CancellationToken cancellationToken)
        {
            Instrucoes = instrucoes;
            PerguntaRecebida = pergunta;
            Ferramentas = ferramentas;
            return Task.FromResult("resposta");
        }
    }

    private sealed class EstoqueMcpFalso : IFerramentasExternas
    {
        public List<FerramentaAssistente> Ferramentas { get; } = [];

        public Task<IReadOnlyList<FerramentaAssistente>> ListarAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FerramentaAssistente>>(Ferramentas);

        public string? AcaoExecutada { get; private set; }

        public Task<ResultadoAcaoExterna> ExecutarAcaoAsync(string ferramenta, JsonElement argumentos, CancellationToken cancellationToken)
        {
            AcaoExecutada = ferramenta;
            return Task.FromResult(new ResultadoAcaoExterna(true, "Movimentação registrada."));
        }
    }

    private sealed class IAQuePedeFerramenta(string ferramenta, string argumentos) : IAssistenteIA
    {
        public List<string> Retornos { get; } = [];

        public async Task<string> ResponderAsync(string instrucoes, string pergunta, IReadOnlyList<FerramentaAssistente> ferramentas, CancellationToken cancellationToken)
        {
            var f = ferramentas.Single(x => x.Nome == ferramenta);
            Retornos.Add(await f.Executar(JsonDocument.Parse(argumentos).RootElement, cancellationToken));
            Retornos.Add(await f.Executar(JsonDocument.Parse(argumentos).RootElement, cancellationToken));
            return "Confira o cartão e clique em Confirmar.";
        }
    }

    private static FerramentaAssistente FerramentaMcp(string nome) =>
        new(nome, "vinda do MCP", """{"type":"object"}""", (_, _) => Task.FromResult("ok"));

    private sealed class VendasFalso : IVendasClient
    {
        public List<VendaResumo> Vendas { get; } = [];
        public VendaDetalhada? Detalhe { get; set; }

        public Task<IReadOnlyList<VendaResumo>> ListarVendasRecentesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<VendaResumo>>(Vendas);

        public Task<VendaDetalhada?> ObterVendaAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Detalhe);
    }

    private static async Task<(IAQueGuarda Ia, EstoqueMcpFalso Estoque, VendasFalso Vendas)> PerguntarAsync(
        string pergunta, Action<EstoqueMcpFalso, VendasFalso>? preparar = null)
    {
        var ia = new IAQueGuarda();
        var estoque = new EstoqueMcpFalso();
        var vendas = new VendasFalso();
        preparar?.Invoke(estoque, vendas);

        await new PerguntarAssistenteHandler(ia, estoque, vendas, new RelogioFixo())
            .Handle(new PerguntarAssistenteCommand(pergunta), CancellationToken.None);

        return (ia, estoque, vendas);
    }

    private static Task<string> Executar(IAQueGuarda ia, string ferramenta, string argumentos = "{}") =>
        ia.Ferramentas.Single(f => f.Nome == ferramenta).Executar(JsonDocument.Parse(argumentos).RootElement, CancellationToken.None);

    [Fact]
    public async Task Handle_DeveMandarPerguntaSemEspacosInstrucoesComADataEAsFerramentas()
    {
        var (ia, _, _) = await PerguntarAsync("  quanto vendi hoje?  ",
            (estoque, _) => estoque.Ferramentas.Add(FerramentaMcp("listar_produtos")));

        Assert.Equal("quanto vendi hoje?", ia.PerguntaRecebida);
        Assert.Contains("27/11/2026", ia.Instrucoes);
        Assert.Equal(["listar_produtos", "resumo_vendas", "obter_venda"], ia.Ferramentas.Select(f => f.Nome));
        Assert.DoesNotContain("indisponíveis", ia.Instrucoes);
    }

    [Fact]
    public async Task Handle_ComServidorMcpFora_DeveSeguirComAVendaEAvisarAIA()
    {
        var (ia, _, _) = await PerguntarAsync("tem arroz?");

        Assert.Equal(["resumo_vendas", "obter_venda"], ia.Ferramentas.Select(f => f.Nome));
        Assert.Contains("estoque e produtos estão indisponíveis", ia.Instrucoes);
    }

    [Fact]
    public async Task Handle_FerramentaDeEscrita_NaoDeveExecutarEDeveDevolverAcaoPendente()
    {
        var gravou = false;
        var estoque = new EstoqueMcpFalso();
        estoque.Ferramentas.Add(new("registrar_movimentacao_estoque", "escrita", """{"type":"object"}""",
            (_, _) => { gravou = true; return Task.FromResult("gravado"); }, RequerConfirmacao: true));
        estoque.Ferramentas.Add(new("obter_produto", "leitura", """{"type":"object"}""",
            (_, _) => Task.FromResult("""{"nome":"Coca","quantidadeEmEstoque":10}""")));
        var ia = new IAQuePedeFerramenta("registrar_movimentacao_estoque",
            """{"produtoId":"c0a1b7e7-3034-4430-ba98-25585d350847","tipo":"Entrada","quantidade":20,"observacoes":"chegou o fornecedor"}""");

        var resposta = await new PerguntarAssistenteHandler(ia, estoque, new VendasFalso(), new RelogioFixo())
            .Handle(new PerguntarAssistenteCommand("dá entrada de 20 cocas"), CancellationToken.None);

        Assert.False(gravou);
        Assert.NotNull(resposta.AcaoPendente);
        Assert.Equal("registrar_movimentacao_estoque", resposta.AcaoPendente!.Ferramenta);
        Assert.Equal(20, resposta.AcaoPendente.Argumentos.GetProperty("quantidade").GetInt32());
        Assert.Equal("Entrada de 20 unidade(s) — Coca (estoque: 10 → 30). Observação: chegou o fornecedor", resposta.AcaoPendente.Descricao);
        Assert.Contains("aguardando_confirmacao", ia.Retornos[0]);
        Assert.Contains("uma ação por vez", ia.Retornos[1]);
    }

    [Fact]
    public async Task Handle_SemFerramentaDeEscrita_NaoDeveTerAcaoPendente()
    {
        var (ia, _, _) = await PerguntarAsync("x");

        var resposta = await new PerguntarAssistenteHandler(ia, new EstoqueMcpFalso(), new VendasFalso(), new RelogioFixo())
            .Handle(new PerguntarAssistenteCommand("oi"), CancellationToken.None);

        Assert.Null(resposta.AcaoPendente);
    }

    [Fact]
    public async Task ConfirmarAcao_DeveExecutarPeloServidorEDevolverAMensagem()
    {
        var estoque = new EstoqueMcpFalso();

        var resultado = await new ConfirmarAcaoAssistenteHandler(estoque).Handle(
            new ConfirmarAcaoAssistenteCommand("registrar_movimentacao_estoque", JsonDocument.Parse("{}").RootElement),
            CancellationToken.None);

        Assert.True(resultado.Sucesso);
        Assert.Equal("Movimentação registrada.", resultado.Mensagem);
        Assert.Equal("registrar_movimentacao_estoque", estoque.AcaoExecutada);
    }

    [Theory]
    [InlineData("", "{}")]
    [InlineData("registrar_movimentacao_estoque", "[]")]
    public void ValidatorConfirmar_DeveRecusarAcaoSemNomeOuArgumentosQueNaoSaoObjeto(string ferramenta, string argumentos)
    {
        var resultado = new ConfirmarAcaoAssistenteCommandValidator()
            .Validate(new ConfirmarAcaoAssistenteCommand(ferramenta, JsonDocument.Parse(argumentos).RootElement));

        Assert.False(resultado.IsValid);
    }

    [Fact]
    public async Task Ferramenta_ResumoVendas_DeveContarSoODiaDeHojeEmBrasilia()
    {
        var (ia, _, _) = await PerguntarAsync("x", (_, vendas) => vendas.Vendas.AddRange(
        [
            new(Guid.NewGuid(), 3, "Confirmada", new DateTime(2026, 11, 27, 3, 30, 0), 50m, null),
            new(Guid.NewGuid(), 2, "Cancelada", new DateTime(2026, 11, 27, 10, 0, 0), 20m, "SemEstoque"),
            new(Guid.NewGuid(), 1, "Confirmada", new DateTime(2026, 11, 27, 2, 30, 0), 999m, null)
        ]));

        using var resultado = JsonDocument.Parse(await Executar(ia, "resumo_vendas", """{"dias":1}"""));

        Assert.Equal(2, resultado.RootElement.GetProperty("totalVendas").GetInt32());
        Assert.Equal(50m, resultado.RootElement.GetProperty("faturamentoConfirmadas").GetDecimal());
        Assert.Equal(1, resultado.RootElement.GetProperty("cancelamentosPorMotivo").GetProperty("SemEstoque").GetInt32());
    }

    [Fact]
    public async Task Ferramenta_ObterVenda_DeveAcharPeloNumeroMesmoComoTexto()
    {
        var (ia, _, _) = await PerguntarAsync("x", (_, vendas) =>
        {
            vendas.Vendas.Add(new(Guid.NewGuid(), 12, "Confirmada", Agora, 30m, null));
            vendas.Detalhe = new VendaDetalhada(12, "Confirmada", Agora, 30m, null, null, [new("Suco", 2, 15m, 30m)]);
        });

        Assert.Contains("\"encontrada\":true", await Executar(ia, "obter_venda", """{"numero":"#12"}"""));
        Assert.Contains("\"encontrada\":false", await Executar(ia, "obter_venda", """{"numero":99}"""));
    }

    [Fact]
    public async Task IAFalsa_DeveRepetirAPergunta()
    {
        var resposta = await new AssistenteIAFalso().ResponderAsync("instrucoes", "oi", [], CancellationToken.None);

        Assert.Contains("\"oi\"", resposta);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validator_DeveRecusarPerguntaVazia(string pergunta)
    {
        var resultado = new PerguntarAssistenteCommandValidator().Validate(new PerguntarAssistenteCommand(pergunta));

        Assert.False(resultado.IsValid);
    }

    [Fact]
    public void Validator_DeveRecusarPerguntaGrandeDemais()
    {
        var pergunta = new string('a', PerguntarAssistenteCommandValidator.TamanhoMaximoPergunta + 1);

        var resultado = new PerguntarAssistenteCommandValidator().Validate(new PerguntarAssistenteCommand(pergunta));

        Assert.False(resultado.IsValid);
    }
}

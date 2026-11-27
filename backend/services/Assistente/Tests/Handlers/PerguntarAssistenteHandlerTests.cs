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

    private sealed class EstoqueFalso : IEstoqueClient
    {
        public List<ProdutoResumo> Produtos { get; } = [];
        public string? NomeRecebido { get; private set; }

        public Task<IReadOnlyList<ProdutoResumo>> ListarProdutosAsync(string? nome, CancellationToken cancellationToken)
        {
            NomeRecebido = nome;
            return Task.FromResult<IReadOnlyList<ProdutoResumo>>(Produtos);
        }
    }

    private sealed class VendasFalso : IVendasClient
    {
        public List<VendaResumo> Vendas { get; } = [];
        public VendaDetalhada? Detalhe { get; set; }

        public Task<IReadOnlyList<VendaResumo>> ListarVendasRecentesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<VendaResumo>>(Vendas);

        public Task<VendaDetalhada?> ObterVendaAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Detalhe);
    }

    private static async Task<(IAQueGuarda Ia, EstoqueFalso Estoque, VendasFalso Vendas)> PerguntarAsync(
        string pergunta, Action<EstoqueFalso, VendasFalso>? preparar = null)
    {
        var ia = new IAQueGuarda();
        var estoque = new EstoqueFalso();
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
        var (ia, _, _) = await PerguntarAsync("  quanto vendi hoje?  ");

        Assert.Equal("quanto vendi hoje?", ia.PerguntaRecebida);
        Assert.Contains("27/11/2026", ia.Instrucoes);
        Assert.Equal(["listar_produtos", "produtos_estoque_baixo", "resumo_vendas", "obter_venda"], ia.Ferramentas.Select(f => f.Nome));
    }

    [Fact]
    public async Task Ferramenta_EstoqueBaixo_DeveTrazerSoOsMenoresQue10DoMenorProMaior()
    {
        var (ia, _, _) = await PerguntarAsync("x", (estoque, _) => estoque.Produtos.AddRange(
        [
            new("Arroz", "Grãos", 10m, 9),
            new("Feijão", "Grãos", 8m, 10),
            new("Sal", "Temperos", 3m, 2)
        ]));

        var resultado = await Executar(ia, "produtos_estoque_baixo");

        Assert.Contains("\"total\":2", resultado);
        Assert.True(resultado.IndexOf("Sal") < resultado.IndexOf("Arroz"));
        Assert.DoesNotContain("Feijão", resultado);
    }

    [Fact]
    public async Task Ferramenta_ListarProdutos_DeveRepassarONome()
    {
        var (ia, estoque, _) = await PerguntarAsync("x");

        await Executar(ia, "listar_produtos", """{"nome":"arroz"}""");

        Assert.Equal("arroz", estoque.NomeRecebido);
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

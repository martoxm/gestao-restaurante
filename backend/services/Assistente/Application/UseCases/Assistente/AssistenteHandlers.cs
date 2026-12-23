using System.Text.Json;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Assistente.Contracts.Assistente;
using GestaoRestaurante.Core.Application.Abstractions;
using MediatR;

namespace GestaoRestaurante.Assistente.Application.UseCases.Assistente;

public class PerguntarAssistenteHandler : IRequestHandler<PerguntarAssistenteCommand, RespostaAssistenteDto>
{
    private readonly IAssistenteIA _assistenteIA;
    private readonly IFerramentasExternas _ferramentasExternas;
    private readonly IVendasClient _vendasClient;
    private readonly IRelogio _relogio;

    public PerguntarAssistenteHandler(IAssistenteIA assistenteIA, IFerramentasExternas ferramentasExternas, IVendasClient vendasClient, IRelogio relogio)
    {
        _assistenteIA = assistenteIA;
        _ferramentasExternas = ferramentasExternas;
        _vendasClient = vendasClient;
        _relogio = relogio;
    }

    public async Task<RespostaAssistenteDto> Handle(PerguntarAssistenteCommand request, CancellationToken cancellationToken)
    {
        var doEstoque = await _ferramentasExternas.ListarAsync(cancellationToken);

        AcaoPendenteDto? acaoPendente = null;
        var ferramentas = doEstoque
            .Select(f => !f.RequerConfirmacao ? f : f with
            {
                Executar = async (args, ct) =>
                {
                    if (acaoPendente is not null)
                        return """{"erro":"Só dá pra preparar uma ação por vez. Peça pro usuário confirmar a primeira antes."}""";

                    var descricao = await DescricaoAcao.MontarAsync(f.Nome, args, doEstoque, ct);
                    acaoPendente = new AcaoPendenteDto(f.Nome, args.Clone(), descricao);
                    return JsonSerializer.Serialize(new
                    {
                        status = "aguardando_confirmacao",
                        mensagem = "A ação AINDA NÃO foi feita. Diga ao usuário, em uma frase, o que vai acontecer e peça pra ele conferir e clicar em Confirmar no cartão abaixo.",
                        descricao
                    });
                }
            })
            .Concat(FerramentasAssistente.Criar(_vendasClient, _relogio))
            .ToList();

        var instrucoes = InstrucoesAssistente.Montar(_relogio.AgoraUtc, estoqueDisponivel: doEstoque.Count > 0);

        var resposta = await _assistenteIA.ResponderAsync(instrucoes, request.Pergunta.Trim(), ferramentas, cancellationToken);
        return new RespostaAssistenteDto(resposta, acaoPendente);
    }
}

public class ConfirmarAcaoAssistenteHandler : IRequestHandler<ConfirmarAcaoAssistenteCommand, ResultadoAcaoAssistenteDto>
{
    private readonly IFerramentasExternas _ferramentasExternas;

    public ConfirmarAcaoAssistenteHandler(IFerramentasExternas ferramentasExternas) => _ferramentasExternas = ferramentasExternas;

    public async Task<ResultadoAcaoAssistenteDto> Handle(ConfirmarAcaoAssistenteCommand request, CancellationToken cancellationToken)
    {
        var resultado = await _ferramentasExternas.ExecutarAcaoAsync(request.Ferramenta, request.Argumentos, cancellationToken);
        return new ResultadoAcaoAssistenteDto(resultado.Sucesso, resultado.Mensagem);
    }
}

internal static class DescricaoAcao
{
    public static async Task<string> MontarAsync(string ferramenta, JsonElement args, IReadOnlyList<FerramentaAssistente> ferramentas, CancellationToken ct)
    {
        if (ferramenta != "registrar_movimentacao_estoque")
            return $"Executar \"{ferramenta}\" com: {args.GetRawText()}";

        var tipo = Texto(args, "tipo") ?? "?";
        var quantidade = args.TryGetProperty("quantidade", out var q) && q.TryGetInt32(out var n) ? n : 0;
        var produtoId = Texto(args, "produtoId");
        var observacoes = Texto(args, "observacoes");

        var produto = $"produto {produtoId}";
        var saldo = "";
        var obter = ferramentas.FirstOrDefault(f => f.Nome == "obter_produto");
        if (obter is not null && produtoId is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(await obter.Executar(JsonSerializer.SerializeToElement(new { id = produtoId }), ct));
                if (doc.RootElement.TryGetProperty("nome", out var nome))
                {
                    produto = nome.GetString() ?? produto;
                    if (doc.RootElement.TryGetProperty("quantidadeEmEstoque", out var atual) && atual.TryGetInt32(out var a))
                    {
                        var depois = tipo.Equals("Saida", StringComparison.OrdinalIgnoreCase) ? a - quantidade : a + quantidade;
                        saldo = $" (estoque: {a} → {depois})";
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        var acao = tipo.Equals("Saida", StringComparison.OrdinalIgnoreCase) ? "Saída" : "Entrada";
        var texto = $"{acao} de {quantidade} unidade(s) — {produto}{saldo}";
        return string.IsNullOrWhiteSpace(observacoes) ? texto : $"{texto}. Observação: {observacoes}";
    }

    private static string? Texto(JsonElement args, string nome) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

internal static class InstrucoesAssistente
{
    public static string Montar(DateTime agoraUtc, bool estoqueDisponivel) => $"""
        Você é o assistente do Gestão Restaurante, um sistema de gestão para restaurantes.
        Responda sempre em português do Brasil, de forma curta e direta (use listas quando ajudar).
        Hoje é {HorarioBrasilia.Converter(agoraUtc):dd/MM/yyyy}, horário de Brasília.

        REGRAS:
        - Para qualquer número, produto, estoque ou venda do restaurante, USE AS FERRAMENTAS.
          Nunca invente dados. Se a ferramenta não trouxer a informação, diga que não encontrou.
        - A única coisa que você consegue MUDAR é registrar entrada ou saída de estoque, com a
          ferramenta registrar_movimentacao_estoque. Antes, ache o Id do produto com listar_produtos
          (se houver mais de um com o mesmo nome, pergunte qual). Assim que tiver o Id, CHAME
          registrar_movimentacao_estoque NA MESMA RESPOSTA — não peça confirmação por texto antes:
          a ferramenta NÃO grava na hora, ela só mostra um cartão com Confirmar/Cancelar, e é o
          cartão que pede a confirmação. Só depois que a ferramenta responder "aguardando_confirmacao",
          diga em uma frase o que vai acontecer e peça pra clicar em Confirmar. Nunca diga que já foi registrado.
          Se faltar o tipo (entrada/saída) ou a quantidade, pergunte antes de chamar.
        - Qualquer outra alteração (criar, editar ou excluir produto, categoria, fornecedor, venda...):
          explique o caminho na tela, mas diga que você mesmo não faz.
        - Para dúvidas de uso, responda só com base no GUIA abaixo. Se o guia não cobrir, diga que não sabe.
        - Se a pergunta não tiver relação com o sistema ou com gestão do restaurante, recuse com educação.
        - Valores em reais no formato R$ 1.234,56.
        - Estoque baixo = menos de {FerramentasAssistente.LimiteEstoqueBaixo} unidades. Para saber quais estão
          baixos, use listar_produtos com tamanhoPagina 100 e filtre pela quantidadeEmEstoque.
        {(estoqueDisponivel ? "" : "- AVISO: as consultas de estoque e produtos estão indisponíveis agora. Se perguntarem disso, diga que não conseguiu consultar e peça pra tentar em alguns minutos.")}

        GUIA DO SISTEMA (menu lateral):
        - Dashboard: cartões com total de produtos, categorias, fornecedores e produtos com estoque baixo
          (menos de 10 unidades), gráficos por categoria e resumo de vendas.
        - Produtos: lista com busca, filtro por categoria e ordenação. "Novo produto" pede Nome, Descrição
          (opcional), Categoria, Preço e Quantidade inicial, e qualquer usuário pode criar. Editar muda nome,
          descrição, categoria e preço, e é só para Admin: o botão Editar não aparece para Funcionário, que
          deve pedir a um Admin. A quantidade só muda por movimentação: o botão "Movimentar" na linha lança
          entrada/saída direto, e qualquer usuário pode usar.
          Excluir produto é só para Admin; excluídos aparecem em "excluídos" e o Admin pode reativar.
        - Categorias: Nome e Descrição (opcional). Editar/excluir só Admin. Não exclui categoria com produtos ativos.
        - Fornecedores: Nome, Telefone e E-mail (opcionais). Editar/excluir só Admin.
        - Movimentações: histórico de entradas e saídas com filtros por produto, período e tipo.
          "Nova movimentação" pede Produto, Tipo (Entrada ou Saída), Quantidade e Observações.
          Saída maior que o estoque é recusada. Quando o estoque cai abaixo de 10, os Admins recebem e-mail.
        - Vendas: "Nova venda" escolhe os produtos, as quantidades e o cartão. A venda passa por
          Pendente → Aguardando pagamento → Confirmada, ou vira Cancelada (sem estoque ou pagamento recusado,
          e aí o estoque volta). Cada venda tem um número (#1, #2...).
        - Usuários (só Admin): lista da equipe, troca de perfil (Admin/Funcionário), desativar acesso
          e convites por e-mail (a pessoa cria a senha pelo link do convite).
        - Assinatura (só Admin): planos Básico e Pro; o teste grátis dura 14 dias e, vencido, o sistema só deixa consultar.
        - Login: "Esqueci a senha" manda um link por e-mail.
        """;
}

internal static class FerramentasAssistente
{
    public const int LimiteEstoqueBaixo = 10;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static IReadOnlyList<FerramentaAssistente> Criar(IVendasClient vendas, IRelogio relogio) =>
    [
        new("resumo_vendas",
            "Resumo das vendas dos últimos N dias contando hoje (dias=1 é só hoje): quantidade por status, faturamento das confirmadas e ticket médio. Considera as 100 vendas mais recentes.",
            """{"type":"object","properties":{"dias":{"type":"integer","minimum":1,"maximum":30,"description":"1 = hoje, 7 = última semana"}}}""",
            async (args, ct) =>
            {
                var dias = Math.Clamp(LerInteiro(args, "dias") ?? 1, 1, 30);
                var inicioUtc = HorarioBrasilia.InicioDoDiaUtc(relogio.AgoraUtc, diasAtras: dias - 1);

                var doPeriodo = (await vendas.ListarVendasRecentesAsync(ct))
                    .Where(v => DateTime.SpecifyKind(v.CriadoEm, DateTimeKind.Utc) >= inicioUtc)
                    .ToList();
                var confirmadas = doPeriodo.Where(v => v.Status == "Confirmada").ToList();

                return Serializar(new
                {
                    periodo = dias == 1 ? "hoje" : $"últimos {dias} dias",
                    totalVendas = doPeriodo.Count,
                    porStatus = doPeriodo.GroupBy(v => v.Status).ToDictionary(g => g.Key, g => g.Count()),
                    faturamentoConfirmadas = confirmadas.Sum(v => v.Total),
                    ticketMedio = confirmadas.Count == 0 ? 0 : Math.Round(confirmadas.Average(v => v.Total), 2),
                    cancelamentosPorMotivo = doPeriodo.Where(v => v.MotivoCancelamento is not null)
                        .GroupBy(v => v.MotivoCancelamento!).ToDictionary(g => g.Key, g => g.Count())
                });
            }),

        new("obter_venda",
            "Detalha uma venda pelo número (ex.: venda #12): status, itens, total e motivo do cancelamento. Procura entre as 100 vendas mais recentes.",
            """{"type":"object","properties":{"numero":{"type":"integer","description":"Número da venda, sem o #"}},"required":["numero"]}""",
            async (args, ct) =>
            {
                var numero = LerInteiro(args, "numero");
                var venda = (await vendas.ListarVendasRecentesAsync(ct)).FirstOrDefault(v => v.Numero == numero);
                var detalhe = venda is null ? null : await vendas.ObterVendaAsync(venda.Id, ct);

                return detalhe is null
                    ? Serializar(new { encontrada = false, numero })
                    : Serializar(new { encontrada = true, venda = detalhe });
            })
    ];

    private static string Serializar(object valor) => JsonSerializer.Serialize(valor, Json);

    private static int? LerInteiro(JsonElement args, string nome) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(nome, out var valor)
            ? valor.ValueKind switch
            {
                JsonValueKind.Number when valor.TryGetInt32(out var n) => n,
                JsonValueKind.String when int.TryParse(valor.GetString()?.TrimStart('#'), out var n) => n,
                _ => null
            }
            : null;
}

internal static class HorarioBrasilia
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateTime Converter(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso);

    public static DateTime InicioDoDiaUtc(DateTime agoraUtc, int diasAtras)
    {
        var inicioLocal = Converter(agoraUtc).Date.AddDays(-diasAtras);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(inicioLocal, DateTimeKind.Unspecified), Fuso);
    }
}

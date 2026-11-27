using System.Text.Json;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Assistente.Contracts.Assistente;
using GestaoRestaurante.Core.Application.Abstractions;
using MediatR;

namespace GestaoRestaurante.Assistente.Application.UseCases.Assistente;

public class PerguntarAssistenteHandler : IRequestHandler<PerguntarAssistenteCommand, RespostaAssistenteDto>
{
    private readonly IAssistenteIA _assistenteIA;
    private readonly IEstoqueClient _estoqueClient;
    private readonly IVendasClient _vendasClient;
    private readonly IRelogio _relogio;

    public PerguntarAssistenteHandler(IAssistenteIA assistenteIA, IEstoqueClient estoqueClient, IVendasClient vendasClient, IRelogio relogio)
    {
        _assistenteIA = assistenteIA;
        _estoqueClient = estoqueClient;
        _vendasClient = vendasClient;
        _relogio = relogio;
    }

    public async Task<RespostaAssistenteDto> Handle(PerguntarAssistenteCommand request, CancellationToken cancellationToken)
    {
        var ferramentas = FerramentasAssistente.Criar(_estoqueClient, _vendasClient, _relogio);
        var instrucoes = InstrucoesAssistente.Montar(_relogio.AgoraUtc);

        var resposta = await _assistenteIA.ResponderAsync(instrucoes, request.Pergunta.Trim(), ferramentas, cancellationToken);
        return new RespostaAssistenteDto(resposta);
    }
}

internal static class InstrucoesAssistente
{
    public static string Montar(DateTime agoraUtc) => $"""
        Você é o assistente do Gestão Restaurante, um sistema de gestão para restaurantes.
        Responda sempre em português do Brasil, de forma curta e direta (use listas quando ajudar).
        Hoje é {HorarioBrasilia.Converter(agoraUtc):dd/MM/yyyy}, horário de Brasília.

        REGRAS:
        - Para qualquer número, produto, estoque ou venda do restaurante, USE AS FERRAMENTAS.
          Nunca invente dados. Se a ferramenta não trouxer a informação, diga que não encontrou.
        - Você só consegue CONSULTAR. Se pedirem pra criar, alterar ou excluir algo, explique
          o caminho na tela, mas diga que você mesmo não faz a alteração.
        - Para dúvidas de uso, responda só com base no GUIA abaixo. Se o guia não cobrir, diga que não sabe.
        - Se a pergunta não tiver relação com o sistema ou com gestão do restaurante, recuse com educação.
        - Valores em reais no formato R$ 1.234,56.

        GUIA DO SISTEMA (menu lateral):
        - Dashboard: cartões com total de produtos, categorias, fornecedores e produtos com estoque baixo
          (menos de 10 unidades), gráficos por categoria e resumo de vendas.
        - Produtos: lista com busca, filtro por categoria e ordenação. "Novo produto" pede Nome, Descrição
          (opcional), Categoria, Preço e Quantidade inicial. Editar muda nome, descrição, categoria e preço;
          a quantidade só muda por movimentação. O botão "Movimentar" na linha lança entrada/saída direto.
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

    public static IReadOnlyList<FerramentaAssistente> Criar(IEstoqueClient estoque, IVendasClient vendas, IRelogio relogio) =>
    [
        new("listar_produtos",
            "Lista os produtos do restaurante (até 100) com categoria, preço e quantidade em estoque. Use 'nome' para filtrar.",
            """{"type":"object","properties":{"nome":{"type":"string","description":"Parte do nome do produto (opcional)"}}}""",
            async (args, ct) =>
            {
                var produtos = await estoque.ListarProdutosAsync(LerTexto(args, "nome"), ct);
                return Serializar(new { total = produtos.Count, produtos });
            }),

        new("produtos_estoque_baixo",
            $"Lista os produtos com estoque baixo (menos de {LimiteEstoqueBaixo} unidades), do menor para o maior estoque.",
            """{"type":"object","properties":{}}""",
            async (_, ct) =>
            {
                var produtos = (await estoque.ListarProdutosAsync(null, ct))
                    .Where(p => p.QuantidadeEmEstoque < LimiteEstoqueBaixo)
                    .OrderBy(p => p.QuantidadeEmEstoque)
                    .ToList();
                return Serializar(new { total = produtos.Count, produtos });
            }),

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

    private static string? LerTexto(JsonElement args, string nome) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.String
            ? valor.GetString()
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

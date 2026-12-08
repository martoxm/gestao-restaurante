using System.ComponentModel;
using GestaoRestaurante.Application.UseCases.MovimentacoesEstoque;
using GestaoRestaurante.Application.UseCases.Produtos;
using GestaoRestaurante.Contracts.MovimentacoesEstoque;
using GestaoRestaurante.Contracts.Produtos;
using GestaoRestaurante.Core.Application.Models;
using MediatR;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GestaoRestaurante.Api.Mcp.Tools;

[McpServerToolType]
public sealed class EstoqueLeituraTools
{
    [McpServerTool(Name = "listar_produtos", ReadOnly = true)]
    [Description("Lista produtos do estoque do restaurante, paginado, com saldo atual. Use para achar o Id de um produto pelo nome.")]
    public static Task<ResultadoPaginado<ProdutoItemListaDto>> ListarProdutos(
        ISender sender,
        [Description("Parte do nome do produto (opcional).")] string? nome = null,
        [Description("Id da categoria para filtrar (opcional).")] Guid? categoriaId = null,
        [Description("Número da página, começando em 1.")] int pagina = 1,
        [Description("Itens por página (máximo 100).")] int tamanhoPagina = 10,
        CancellationToken cancellationToken = default)
        => sender.Send(new ListarProdutosQuery(pagina, tamanhoPagina, nome, categoriaId), cancellationToken);

    [McpServerTool(Name = "obter_produto", ReadOnly = true)]
    [Description("Detalhes de um produto (preço, categoria, quantidade em estoque) pelo Id.")]
    public static async Task<ProdutoDetalhesDto> ObterProduto(
        ISender sender,
        [Description("Id (Guid) do produto. Se não souber, use listar_produtos antes.")] Guid id,
        CancellationToken cancellationToken = default)
    {
        return await sender.Send(new ObterProdutoPorIdQuery(id), cancellationToken)
            ?? throw new McpException($"Produto {id} não encontrado.");
    }

    [McpServerTool(Name = "listar_movimentacoes_estoque", ReadOnly = true)]
    [Description("Histórico de entradas e saídas de estoque, filtrável por produto, tipo e período. Mais recentes primeiro.")]
    public static Task<ResultadoPaginado<MovimentacaoEstoqueItemListaDto>> ListarMovimentacoesEstoque(
        ISender sender,
        [Description("Id do produto (opcional).")] Guid? produtoId = null,
        [Description("\"Entrada\" ou \"Saida\" (opcional).")] string? tipo = null,
        [Description("Data inicial, formato ISO 8601 (opcional).")] DateTime? dataInicio = null,
        [Description("Data final, formato ISO 8601 (opcional).")] DateTime? dataFim = null,
        [Description("Número da página, começando em 1.")] int pagina = 1,
        [Description("Itens por página (máximo 100).")] int tamanhoPagina = 10,
        CancellationToken cancellationToken = default)
        => sender.Send(
            new ListarMovimentacoesEstoqueQuery(pagina, tamanhoPagina, produtoId, tipo, dataInicio, dataFim),
            cancellationToken);
}

namespace GestaoRestaurante.Assistente.Application.Abstractions.Services;


public record ProdutoResumo(string Nome, string Categoria, decimal Preco, int QuantidadeEmEstoque);

public record VendaResumo(Guid Id, int Numero, string Status, DateTime CriadoEm, decimal Total, string? MotivoCancelamento);

public record ItemVendaResumo(string Produto, int Quantidade, decimal PrecoUnitario, decimal Subtotal);

public record VendaDetalhada(int Numero, string Status, DateTime CriadoEm, decimal Total,
    string? MotivoCancelamento, string? DetalheCancelamento, IReadOnlyList<ItemVendaResumo> Itens);

public interface IEstoqueClient
{
    Task<IReadOnlyList<ProdutoResumo>> ListarProdutosAsync(string? nome, CancellationToken cancellationToken);
}

public interface IVendasClient
{
    Task<IReadOnlyList<VendaResumo>> ListarVendasRecentesAsync(CancellationToken cancellationToken);

    Task<VendaDetalhada?> ObterVendaAsync(Guid id, CancellationToken cancellationToken);
}

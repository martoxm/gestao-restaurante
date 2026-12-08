namespace GestaoRestaurante.Assistente.Application.Abstractions.Services;


public record VendaResumo(Guid Id, int Numero, string Status, DateTime CriadoEm, decimal Total, string? MotivoCancelamento);

public record ItemVendaResumo(string Produto, int Quantidade, decimal PrecoUnitario, decimal Subtotal);

public record VendaDetalhada(int Numero, string Status, DateTime CriadoEm, decimal Total,
    string? MotivoCancelamento, string? DetalheCancelamento, IReadOnlyList<ItemVendaResumo> Itens);

public interface IVendasClient
{
    Task<IReadOnlyList<VendaResumo>> ListarVendasRecentesAsync(CancellationToken cancellationToken);

    Task<VendaDetalhada?> ObterVendaAsync(Guid id, CancellationToken cancellationToken);
}

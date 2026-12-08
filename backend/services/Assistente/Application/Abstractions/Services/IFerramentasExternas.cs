using System.Text.Json;

namespace GestaoRestaurante.Assistente.Application.Abstractions.Services;

public interface IFerramentasExternas
{
    Task<IReadOnlyList<FerramentaAssistente>> ListarAsync(CancellationToken cancellationToken);

    Task<ResultadoAcaoExterna> ExecutarAcaoAsync(string ferramenta, JsonElement argumentos, CancellationToken cancellationToken);
}

public record ResultadoAcaoExterna(bool Sucesso, string Mensagem);

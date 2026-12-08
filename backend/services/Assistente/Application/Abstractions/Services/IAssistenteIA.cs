using System.Text.Json;

namespace GestaoRestaurante.Assistente.Application.Abstractions.Services;

public interface IAssistenteIA
{
    Task<string> ResponderAsync(
        string instrucoes,
        string pergunta,
        IReadOnlyList<FerramentaAssistente> ferramentas,
        CancellationToken cancellationToken);
}

public record FerramentaAssistente(
    string Nome,
    string Descricao,
    string ParametrosJsonSchema,
    Func<JsonElement, CancellationToken, Task<string>> Executar,
    bool RequerConfirmacao = false);

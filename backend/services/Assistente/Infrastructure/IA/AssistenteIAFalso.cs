using GestaoRestaurante.Assistente.Application.Abstractions.Services;

namespace GestaoRestaurante.Assistente.Infrastructure.IA;

public class AssistenteIAFalso : IAssistenteIA
{
    public Task<string> ResponderAsync(string instrucoes, string pergunta, IReadOnlyList<FerramentaAssistente> ferramentas, CancellationToken cancellationToken) =>
        Task.FromResult(
            $"(Assistente em modo de teste) Recebi a sua pergunta: \"{pergunta}\". " +
            "Quando a IA de verdade estiver ligada, eu vou responder com os dados do seu restaurante.");
}

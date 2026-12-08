using GestaoRestaurante.Core.Application.Abstractions;
using GestaoRestaurante.Core.Application.Exceptions;
using Microsoft.Extensions.Configuration;

namespace GestaoRestaurante.Api.Mcp.Services;

public sealed class McpUsuarioAtualService : IUsuarioAtualService, IDefinidorRestauranteAtual
{
    public McpUsuarioAtualService(IConfiguration configuration)
    {
        if (Guid.TryParse(configuration["Mcp:RestauranteId"], out var restauranteId))
            RestauranteId = restauranteId;
    }

    public Guid? RestauranteId { get; private set; }

    public void Definir(Guid restauranteId) => RestauranteId = restauranteId;

    public Guid ObterRestauranteIdObrigatorio() =>
        RestauranteId ?? throw new SessaoInvalidaException();
}

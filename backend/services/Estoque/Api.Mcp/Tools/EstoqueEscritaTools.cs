using System.ComponentModel;
using FluentValidation;
using GestaoRestaurante.Application.UseCases.MovimentacoesEstoque;
using GestaoRestaurante.Core.Application.Exceptions;
using GestaoRestaurante.Core.Domain;
using GestaoRestaurante.Core.Seguranca;
using GestaoRestaurante.Domain.Enums;
using MediatR;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace GestaoRestaurante.Api.Mcp.Tools;

[McpServerToolType]
public sealed class EstoqueEscritaTools
{
    [McpServerTool(Name = "registrar_movimentacao_estoque", Destructive = false, Idempotent = false)]
    [Description("Registra entrada ou saída de estoque de um produto. Saída maior que o saldo é recusada. Confirme com o usuário antes de chamar.")]
    public static async Task<CallToolResult> RegistrarMovimentacaoEstoque(
        ISender sender,
        IServiceProvider services,
        [Description("Id (Guid) do produto. Se não souber, use listar_produtos antes.")] Guid produtoId,
        [Description("\"Entrada\" ou \"Saida\".")] string tipo,
        [Description("Quantidade, maior que zero.")] int quantidade,
        [Description("Observação livre, até 500 caracteres (opcional).")] string? observacoes = null,
        CancellationToken cancellationToken = default)
    {
        var usuario = services.GetService<IHttpContextAccessor>()?.HttpContext?.User;
        if (string.Equals(usuario?.FindFirst(BloqueioRestauranteExtensions.ClaimRestauranteLiberado)?.Value, "false", StringComparison.OrdinalIgnoreCase))
            return Erro("Restaurante sem plano ativo: o período de teste terminou ou o acesso foi suspenso. Dá pra consultar, mas não registrar movimentação.");

        if (!Enum.TryParse<TipoMovimentacaoEstoque>(tipo, ignoreCase: true, out var tipoEnum)
            || !Enum.IsDefined(tipoEnum) || int.TryParse(tipo, out _))
            return Erro("tipo: use \"Entrada\" ou \"Saida\".");

        try
        {
            var id = await sender.Send(
                new CriarMovimentacaoEstoqueCommand(produtoId, tipoEnum, quantidade, observacoes),
                cancellationToken);

            return Texto($"Movimentação registrada (Id {id}): {tipoEnum} de {quantidade} unidade(s) no produto {produtoId}.");
        }
        catch (ValidationException ex)
        {
            var erros = ex.Errors.Select(e => string.IsNullOrEmpty(e.PropertyName)
                ? e.ErrorMessage
                : $"{char.ToLowerInvariant(e.PropertyName[0])}{e.PropertyName[1..]}: {e.ErrorMessage}");
            return Erro(string.Join("\n", erros));
        }
        catch (DomainException ex) { return Erro(ex.Message); }
        catch (NaoEncontradoException ex) { return Erro(ex.Message); }
    }

    private static CallToolResult Texto(string texto) =>
        new() { Content = [new TextContentBlock { Text = texto }] };

    private static CallToolResult Erro(string texto) =>
        new() { Content = [new TextContentBlock { Text = texto }], IsError = true };
}

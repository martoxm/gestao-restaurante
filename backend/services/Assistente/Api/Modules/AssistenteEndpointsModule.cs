using Asp.Versioning;
using GestaoRestaurante.Assistente.Application.UseCases.Assistente;
using GestaoRestaurante.Assistente.Contracts.Assistente;
using GestaoRestaurante.Core.Api;
using MediatR;

namespace GestaoRestaurante.Assistente.Api.Modules;

public class AssistenteEndpointsModule : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var versionSet = app.NewApiVersionSet()
            .HasApiVersion(new ApiVersion(1, 0))
            .ReportApiVersions()
            .Build();

        var group = app.MapGroup("/api/v{version:apiVersion}/assistente")
            .WithApiVersionSet(versionSet)
            .WithTags("Assistente")
            .RequireAuthorization();

        group.MapPost("/perguntar", Perguntar)
            .WithName("PerguntarAssistente")
            .WithSummary("Faz uma pergunta ao assistente")
            .WithDescription("Recebe uma pergunta em texto (até 500 caracteres) e devolve a resposta do assistente. Por enquanto a IA é de teste e devolve uma resposta fixa.")
            .Produces<RespostaAssistenteDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        group.MapPost("/confirmar-acao", ConfirmarAcao)
            .WithName("ConfirmarAcaoAssistente")
            .WithSummary("Executa a ação que o assistente preparou")
            .WithDescription("Recebe a ação pendente que veio na resposta do /perguntar (ferramenta + argumentos), depois que o usuário clicou em Confirmar, e executa pelo servidor MCP do Estoque.")
            .Produces<ResultadoAcaoAssistenteDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> ConfirmarAcao(ConfirmarAcaoAssistenteRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new ConfirmarAcaoAssistenteCommand(request.Ferramenta, request.Argumentos), cancellationToken);
        return Results.Ok(resultado);
    }

    private static async Task<IResult> Perguntar(PerguntarAssistenteRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var resposta = await sender.Send(new PerguntarAssistenteCommand(request.Pergunta), cancellationToken);
        return Results.Ok(resposta);
    }
}

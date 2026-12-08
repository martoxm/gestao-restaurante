using GestaoRestaurante.Assistente.Contracts.Assistente;
using System.Text.Json;
using MediatR;

namespace GestaoRestaurante.Assistente.Application.UseCases.Assistente;

public record PerguntarAssistenteCommand(string Pergunta) : IRequest<RespostaAssistenteDto>;

public record ConfirmarAcaoAssistenteCommand(string Ferramenta, JsonElement Argumentos) : IRequest<ResultadoAcaoAssistenteDto>;

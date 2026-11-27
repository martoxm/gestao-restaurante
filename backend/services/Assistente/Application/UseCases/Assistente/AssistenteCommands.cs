using GestaoRestaurante.Assistente.Contracts.Assistente;
using MediatR;

namespace GestaoRestaurante.Assistente.Application.UseCases.Assistente;

public record PerguntarAssistenteCommand(string Pergunta) : IRequest<RespostaAssistenteDto>;

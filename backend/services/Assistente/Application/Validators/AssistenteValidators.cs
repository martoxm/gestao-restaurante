using FluentValidation;
using GestaoRestaurante.Assistente.Application.UseCases.Assistente;

namespace GestaoRestaurante.Assistente.Application.Validators;

public class PerguntarAssistenteCommandValidator : AbstractValidator<PerguntarAssistenteCommand>
{
    public const int TamanhoMaximoPergunta = 500;

    public PerguntarAssistenteCommandValidator()
    {
        RuleFor(command => command.Pergunta)
            .NotEmpty().WithMessage("Escreva uma pergunta.")
            .MaximumLength(TamanhoMaximoPergunta).WithMessage($"A pergunta pode ter no máximo {TamanhoMaximoPergunta} caracteres.");
    }
}

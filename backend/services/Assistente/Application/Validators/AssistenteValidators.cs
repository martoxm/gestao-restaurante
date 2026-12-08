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

public class ConfirmarAcaoAssistenteCommandValidator : AbstractValidator<ConfirmarAcaoAssistenteCommand>
{
    public ConfirmarAcaoAssistenteCommandValidator()
    {
        RuleFor(command => command.Ferramenta)
            .NotEmpty().WithMessage("Informe a ação.")
            .MaximumLength(100).WithMessage("Ação inválida.");

        RuleFor(command => command.Argumentos)
            .Must(argumentos => argumentos.ValueKind == System.Text.Json.JsonValueKind.Object)
            .WithMessage("Os dados da ação são inválidos.");
    }
}

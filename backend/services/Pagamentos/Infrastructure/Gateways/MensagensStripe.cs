using Stripe;

namespace GestaoRestaurante.Pagamentos.Infrastructure.Gateways;

internal static class MensagensStripe
{
    private static readonly Dictionary<string, string> Traducoes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["insufficient_funds"] = "Cartão sem saldo suficiente.",
        ["generic_decline"] = "Cartão recusado pelo banco emissor.",
        ["card_declined"] = "Cartão recusado pelo banco emissor.",
        ["lost_card"] = "Cartão recusado: cartão perdido.",
        ["stolen_card"] = "Cartão recusado: cartão roubado.",
        ["fraudulent"] = "Pagamento recusado por suspeita de fraude.",
        ["expired_card"] = "Cartão vencido.",
        ["incorrect_cvc"] = "Código de segurança (CVC) incorreto.",
        ["invalid_cvc"] = "Código de segurança (CVC) inválido.",
        ["incorrect_number"] = "Número do cartão incorreto.",
        ["invalid_number"] = "Número do cartão inválido.",
        ["invalid_expiry_month"] = "Mês de validade inválido.",
        ["invalid_expiry_year"] = "Ano de validade inválido.",
        ["processing_error"] = "Erro ao processar o cartão. Tente de novo.",
        ["card_velocity_exceeded"] = "Limite de tentativas do cartão excedido.",
        ["do_not_honor"] = "Cartão recusado pelo banco emissor.",
        ["authentication_required"] = "O banco exige autenticação do cartão.",
        ["withdrawal_count_limit_exceeded"] = "Limite do cartão excedido.",
        ["pickup_card"] = "Cartão recusado pelo banco emissor.",
        ["restricted_card"] = "Cartão com restrição de uso.",
        ["currency_not_supported"] = "Cartão não aceita essa moeda.",
    };

    public static string Traduzir(StripeError? erro) =>
        Traduzir(erro?.DeclineCode, erro?.Code);

    public static string Traduzir(string? declineCode, string? code)
    {
        if (declineCode is not null && Traducoes.TryGetValue(declineCode, out var porDecline))
            return porDecline;
        if (code is not null && Traducoes.TryGetValue(code, out var porCodigo))
            return porCodigo;
        return "Pagamento recusado pela operadora do cartão.";
    }
}

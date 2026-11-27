namespace GestaoRestaurante.Assistente.Infrastructure.IA;

public class AssistenteSettings
{
    public const string Secao = "Assistente";

    public string Provedor { get; set; } = "Falso";
}

public class GroqSettings
{
    public const string Secao = "Groq";

    public string ChaveApi { get; set; } = string.Empty;

    public string Url { get; set; } = "https://api.groq.com/openai/v1";

    public string Modelo { get; set; } = "openai/gpt-oss-120b";
}

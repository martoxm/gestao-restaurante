using System.Text.Json;

namespace GestaoRestaurante.Assistente.Contracts.Assistente;

public record PerguntarAssistenteRequest(string Pergunta);

public record RespostaAssistenteDto(string Resposta, AcaoPendenteDto? AcaoPendente = null);

public record AcaoPendenteDto(string Ferramenta, JsonElement Argumentos, string Descricao);

public record ConfirmarAcaoAssistenteRequest(string Ferramenta, JsonElement Argumentos);

public record ResultadoAcaoAssistenteDto(bool Sucesso, string Mensagem);

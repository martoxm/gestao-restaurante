namespace GestaoRestaurante.Identidade.Contracts.Auth;

public record LoginResponse(string Token, string RefreshToken, string Nome, string Email);

public record SessaoResponse(string Token, string Nome, string Email);

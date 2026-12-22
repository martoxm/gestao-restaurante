using GestaoRestaurante.Identidade.Contracts.Auth;

namespace GestaoRestaurante.Identidade.Api.Auth;

public static class CookieRefreshToken
{
    public const string Nome = "refreshToken";

    private static readonly TimeSpan Duracao = TimeSpan.FromDays(14);

    private static string Caminho(HttpContext http) =>
        http.RequestServices.GetRequiredService<IConfiguration>()["CookieRefreshToken:Path"]
            ?? "/identidade/api/v1/auth";

    private static SameSiteMode MesmoSite(HttpContext http) =>
        http.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment()
            ? SameSiteMode.None
            : SameSiteMode.Strict;

    private static CookieOptions Opcoes(HttpContext http) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = MesmoSite(http),
        Path = Caminho(http),
        MaxAge = Duracao,
        IsEssential = true
    };

    public static SessaoResponse Gravar(HttpContext http, LoginResponse resposta)
    {
        http.Response.Cookies.Append(Nome, resposta.RefreshToken, Opcoes(http));
        return new SessaoResponse(resposta.Token, resposta.Nome, resposta.Email);
    }

    public static string? Ler(HttpContext http) =>
        http.Request.Cookies.TryGetValue(Nome, out var valor) ? valor : null;

    public static void Apagar(HttpContext http) =>
        http.Response.Cookies.Delete(Nome, Opcoes(http));
}

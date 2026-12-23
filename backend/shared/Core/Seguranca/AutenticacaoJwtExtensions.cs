using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GestaoRestaurante.Core.Seguranca;

public static class AutenticacaoJwtExtensions
{
    private const int TamanhoMinimoSegredoEmBytes = 32;

    public static IServiceCollection AddAutenticacaoJwt(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? throw new InvalidOperationException("A seção 'Jwt' não está configurada.");

        ValidarSegredo(jwt.Secret);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),

                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddAuthorization();

        return services;
    }

    private static void ValidarSegredo(string? segredo)
    {
        const string comoResolver =
            "Defina a variável de ambiente Jwt__Secret (ou o user-secret Jwt:Secret), " +
            "com o mesmo valor em todas as APIs.";

        if (string.IsNullOrWhiteSpace(segredo))
            throw new InvalidOperationException($"O Jwt:Secret não está configurado. {comoResolver}");

        if (Encoding.UTF8.GetByteCount(segredo) < TamanhoMinimoSegredoEmBytes)
            throw new InvalidOperationException(
                $"O Jwt:Secret é curto demais: precisa ter pelo menos {TamanhoMinimoSegredoEmBytes} bytes. {comoResolver}");
    }
}

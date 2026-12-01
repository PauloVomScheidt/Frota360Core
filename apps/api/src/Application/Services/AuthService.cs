using Frota360.Application.Common;
using Frota360.Application.DTOs.Usuario.Request;
using Frota360.Application.DTOs.Usuario.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.Services
{
    public class AuthService(IUsuarioRepository repository,
                             IEmpresaRepository empresaRepository,
                             ITokenService tokenService,
                             IEmailService emailService,
                             FrontendSettings frontendSettings,
                             ILogger<AuthService> logger) : IAuthService
    {
        private static readonly TimeSpan RefreshTokenValidade = TimeSpan.FromDays(7);
        private static readonly TimeSpan ResetSenhaValidade = TimeSpan.FromMinutes(30);

        public async Task<AuthResponse?> LoginAsync(LoginRequest request)
        {
            try
            {
                LogTentativaDeLoginParaOEmail(logger, request.Email);

                var usuario = await repository.GetByEmailAsync(request.Email);

                if (usuario is null)
                {
                    LogTentativaDeLoginComUsuarioInexistente(logger, request.Email);
                    return null;
                }

                if (!usuario.Ativo)
                {
                    LogTentativaDeLoginDeUsuarioDesativado(logger, usuario.Id);
                    return null;
                }

                if (!BCrypt.Net.BCrypt.Verify(request.Senha, usuario.SenhaHash))
                {
                    LogTentativaDeLoginComSenhaInvalida(logger, request.Email);
                    return null;
                }

                var refreshToken = await RotacionarRefreshTokenAsync(usuario);

                LogLoginRealizadoComSucesso(logger, usuario.Id, usuario.Email);

                return await MontarRespostaAsync(usuario, refreshToken);
            }
            catch (Exception ex)
            {
                LogErroDuranteLoginDoUsuario(logger, ex, request.Email);
                throw;
            }
        }

        public async Task<AuthResponse?> RefreshAsync(RefreshTokenRequest request)
        {
            try
            {
                var usuario = await repository.GetByRefreshTokenHashAsync(TokenHelper.Hash(request.RefreshToken));

                if (usuario is null)
                {
                    LogTentativaDeRefreshComTokenDesconhecido(logger);
                    return null;
                }

                if (usuario.RefreshTokenExpiraEm is null || usuario.RefreshTokenExpiraEm < DateTime.Now)
                {
                    LogTentativaDeRefreshComTokenExpirado(logger, usuario.Id);
                    return null;
                }

                if (!usuario.Ativo)
                {
                    LogTentativaDeRefreshDeUsuarioDesativado(logger, usuario.Id);
                    return null;
                }

                var refreshToken = await RotacionarRefreshTokenAsync(usuario);

                LogTokenRenovadoComSucesso(logger, usuario.Id);

                return await MontarRespostaAsync(usuario, refreshToken);
            }
            catch (Exception ex)
            {
                LogErroAoRenovarToken(logger, ex);
                throw;
            }
        }

        public async Task LogoutAsync(int usuarioId)
        {
            var usuario = await repository.GetByIdAsync(usuarioId);

            if (usuario is null)
                return;

            usuario.RefreshTokenHash = null;
            usuario.RefreshTokenExpiraEm = null;
            await repository.UpdateAsync(usuario);

            LogLogoutRealizado(logger, usuarioId);
        }

        public async Task EsqueciSenhaAsync(EsqueciSenhaRequest request)
        {
            var usuario = await repository.GetByEmailAsync(request.Email);

            // Resposta sempre neutra: nunca revelamos se o e-mail existe
            if (usuario is null || !usuario.Ativo)
            {
                LogPedidoDeResetParaEMailNao(logger);
                return;
            }

            var token = tokenService.GerarRefreshToken();

            usuario.ResetSenhaTokenHash = TokenHelper.Hash(token);
            usuario.ResetSenhaExpiraEm = DateTime.Now.Add(ResetSenhaValidade);
            await repository.UpdateAsync(usuario);

            var link = $"{frontendSettings.BaseUrl.TrimEnd('/')}/redefinir-senha?token={Uri.EscapeDataString(token)}";

            await emailService.EnviarAsync(usuario.Email, "Redefinição de senha — Frota360", CorpoDeEmail.ComLink(
                chamada: "Recebemos um pedido para redefinir a senha da sua conta no Frota360.",
                acao: "Criar uma nova senha (link válido por 30 minutos)",
                link: link,
                aviso: "Se você não fez este pedido, ignore este e-mail — sua senha continua a mesma."));

            LogEMailDeResetDeSenhaEnviado(logger, usuario.Id);
        }

        public async Task<bool> RedefinirSenhaAsync(RedefinirSenhaRequest request)
        {
            var usuario = await repository.GetByResetSenhaTokenHashAsync(TokenHelper.Hash(request.Token));

            if (usuario is null || usuario.ResetSenhaExpiraEm is null || usuario.ResetSenhaExpiraEm < DateTime.Now)
            {
                LogTentativaDeRedefinicaoComTokenInvalidoOu(logger);
                return false;
            }

            if (!usuario.Ativo)
            {
                LogTentativaDeRedefinicaoDeSenhaDeUsuario(logger, usuario.Id);
                return false;
            }

            usuario.SenhaHash = BCrypt.Net.BCrypt.HashPassword(request.NovaSenha);
            usuario.ResetSenhaTokenHash = null;
            usuario.ResetSenhaExpiraEm = null;

            // Derruba sessões antigas: quem tiver o refresh token anterior perde o acesso
            usuario.RefreshTokenHash = null;
            usuario.RefreshTokenExpiraEm = null;

            await repository.UpdateAsync(usuario);

            LogSenhaRedefinidaComSucesso(logger, usuario.Id);

            return true;
        }

        private async Task<AuthResponse> MontarRespostaAsync(Usuario usuario, string refreshToken) => new()
        {
            Token = tokenService.GerarToken(usuario),
            RefreshToken = refreshToken,
            Nome = usuario.Nome,
            Email = usuario.Email,
            Role = usuario.Role,
            NomeEmpresa = (await empresaRepository.GetByIdAsync(usuario.EmpresaId))?.Nome ?? string.Empty
        };

        /// <summary>Gera um novo refresh token, persiste apenas o hash e devolve o valor em claro.</summary>
        private async Task<string> RotacionarRefreshTokenAsync(Usuario usuario)
        {
            var refreshToken = tokenService.GerarRefreshToken();

            usuario.RefreshTokenHash = TokenHelper.Hash(refreshToken);
            usuario.RefreshTokenExpiraEm = DateTime.Now.Add(RefreshTokenValidade);
            await repository.UpdateAsync(usuario);

            return refreshToken;
        }

        private static readonly Action<ILogger, string, Exception?> _logTentativaDeLoginParaOEmail =
            LoggerMessage.Define<string>(LogLevel.Information, default, "Tentativa de login para o email {Email}");
        private static void LogTentativaDeLoginParaOEmail(ILogger logger, string email) => _logTentativaDeLoginParaOEmail(logger, email, null);

        private static readonly Action<ILogger, string, Exception?> _logTentativaDeLoginComUsuarioInexistente =
            LoggerMessage.Define<string>(LogLevel.Warning, default, "Tentativa de login com usuário inexistente. Email {Email}");
        private static void LogTentativaDeLoginComUsuarioInexistente(ILogger logger, string email) => _logTentativaDeLoginComUsuarioInexistente(logger, email, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeLoginDeUsuarioDesativado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de login de usuário desativado. Id {Id}");
        private static void LogTentativaDeLoginDeUsuarioDesativado(ILogger logger, int id) => _logTentativaDeLoginDeUsuarioDesativado(logger, id, null);

        private static readonly Action<ILogger, string, Exception?> _logTentativaDeLoginComSenhaInvalida =
            LoggerMessage.Define<string>(LogLevel.Warning, default, "Tentativa de login com senha inválida. Email {Email}");
        private static void LogTentativaDeLoginComSenhaInvalida(ILogger logger, string email) => _logTentativaDeLoginComSenhaInvalida(logger, email, null);

        private static readonly Action<ILogger, int, string, Exception?> _logLoginRealizadoComSucesso =
            LoggerMessage.Define<int, string>(LogLevel.Information, default, "Login realizado com sucesso. Id {Id} | Email {Email}");
        private static void LogLoginRealizadoComSucesso(ILogger logger, int id, string email) => _logLoginRealizadoComSucesso(logger, id, email, null);

        private static readonly Action<ILogger, string, Exception?> _logErroDuranteLoginDoUsuario =
            LoggerMessage.Define<string>(LogLevel.Error, default, "Erro durante login do usuário {Email}");
        private static void LogErroDuranteLoginDoUsuario(ILogger logger, Exception ex, string email) => _logErroDuranteLoginDoUsuario(logger, email, ex);

        private static readonly Action<ILogger, Exception?> _logTentativaDeRefreshComTokenDesconhecido =
            LoggerMessage.Define(LogLevel.Warning, default, "Tentativa de refresh com token desconhecido");
        private static void LogTentativaDeRefreshComTokenDesconhecido(ILogger logger) => _logTentativaDeRefreshComTokenDesconhecido(logger, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRefreshComTokenExpirado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de refresh com token expirado. Id {Id}");
        private static void LogTentativaDeRefreshComTokenExpirado(ILogger logger, int id) => _logTentativaDeRefreshComTokenExpirado(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRefreshDeUsuarioDesativado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de refresh de usuário desativado. Id {Id}");
        private static void LogTentativaDeRefreshDeUsuarioDesativado(ILogger logger, int id) => _logTentativaDeRefreshDeUsuarioDesativado(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTokenRenovadoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Token renovado com sucesso. Id {Id}");
        private static void LogTokenRenovadoComSucesso(ILogger logger, int id) => _logTokenRenovadoComSucesso(logger, id, null);

        private static readonly Action<ILogger, Exception?> _logErroAoRenovarToken =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao renovar token");
        private static void LogErroAoRenovarToken(ILogger logger, Exception ex) => _logErroAoRenovarToken(logger, ex);

        private static readonly Action<ILogger, int, Exception?> _logLogoutRealizado =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Logout realizado. Id {Id}");
        private static void LogLogoutRealizado(ILogger logger, int id) => _logLogoutRealizado(logger, id, null);

        private static readonly Action<ILogger, Exception?> _logPedidoDeResetParaEMailNao =
            LoggerMessage.Define(LogLevel.Information, default, "Pedido de reset para e-mail não elegível");
        private static void LogPedidoDeResetParaEMailNao(ILogger logger) => _logPedidoDeResetParaEMailNao(logger, null);

        private static readonly Action<ILogger, int, Exception?> _logEMailDeResetDeSenhaEnviado =
            LoggerMessage.Define<int>(LogLevel.Information, default, "E-mail de reset de senha enviado. Id {Id}");
        private static void LogEMailDeResetDeSenhaEnviado(ILogger logger, int id) => _logEMailDeResetDeSenhaEnviado(logger, id, null);

        private static readonly Action<ILogger, Exception?> _logTentativaDeRedefinicaoComTokenInvalidoOu =
            LoggerMessage.Define(LogLevel.Warning, default, "Tentativa de redefinição com token inválido ou expirado");
        private static void LogTentativaDeRedefinicaoComTokenInvalidoOu(ILogger logger) => _logTentativaDeRedefinicaoComTokenInvalidoOu(logger, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRedefinicaoDeSenhaDeUsuario =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de redefinição de senha de usuário desativado. Id {Id}");
        private static void LogTentativaDeRedefinicaoDeSenhaDeUsuario(ILogger logger, int id) => _logTentativaDeRedefinicaoDeSenhaDeUsuario(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logSenhaRedefinidaComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Senha redefinida com sucesso. Id {Id}");
        private static void LogSenhaRedefinidaComSucesso(ILogger logger, int id) => _logSenhaRedefinidaComSucesso(logger, id, null);
    }
}

using Frota360.Application.Common;
using Frota360.Application.DTOs.Usuario.Request;
using Frota360.Application.DTOs.Usuario.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.Services
{
    public class UsuarioService(IUsuarioRepository repository,
                                IEmpresaRepository empresaRepository,
                                IDocumentoRepository documentoRepository,
                                ICurrentUserService currentUser,
                                IAuditoriaService auditoria,
                                ILogger<UsuarioService> logger) : IUsuarioService
    {
        public async Task<IEnumerable<UsuarioResponse>> ListarAsync()
        {
            var usuarios = await repository.GetAllByEmpresaAsync(currentUser.EmpresaId);
            return usuarios.Select(ToResponse);
        }

        public async Task<PerfilResponse?> ObterPerfilAsync()
        {
            var usuario = await repository.GetByIdAsync(currentUser.UsuarioId);
            return usuario is null ? null : await ToPerfilResponseAsync(usuario);
        }

        public async Task<PerfilResponse?> AtualizarPerfilAsync(AtualizarPerfilRequest request)
        {
            // O alvo é sempre o dono do token: um id vindo no corpo não teria efeito nenhum.
            var usuario = await repository.GetByIdAsync(currentUser.UsuarioId);

            if (usuario is null)
                return null;

            // Em branco vira nulo: o índice único filtrado (EmpresaId, CPF) ignora quem não
            // informou, e uma string vazia colidiria com todas as outras strings vazias.
            var cpf = string.IsNullOrWhiteSpace(request.CPF) ? null : request.CPF.Trim();

            if (cpf is not null && cpf != usuario.CPF
                && await repository.ExisteCpfNaEmpresaAsync(usuario.EmpresaId, cpf, usuario.Id))
                throw new InvalidOperationException("Já existe um usuário com este CPF nesta empresa.");

            var nome = request.Nome.Trim();
            var recebeResumo = request.RecebeResumoSemanal ?? usuario.RecebeResumoSemanal;

            // Diff montado antes da mutação. O builder é campo a campo por desenho: hash de
            // senha e tokens não têm como entrar por reflexão sobre a entidade.
            var alteracoes = new AlteracoesBuilder()
                .Comparar("Nome", usuario.Nome, nome)
                .Comparar("CPF", usuario.CPF, cpf)
                .Comparar("Data de nascimento", usuario.DataNascimento, request.DataNascimento)
                .Comparar("Recebe o resumo semanal", usuario.RecebeResumoSemanal, recebeResumo)
                .Construir();

            usuario.Nome = nome;
            usuario.CPF = cpf;
            usuario.DataNascimento = request.DataNascimento;
            usuario.RecebeResumoSemanal = recebeResumo;

            await repository.UpdateAsync(usuario);

            LogUsuarioAtualizouOProprioPerfil(logger, usuario.Id);

            // A sessão não é revogada: mudar o próprio nome não é evento de segurança como a
            // troca de papel. O claim `name` do token segue o antigo até o próximo refresh.
            await auditoria.RegistrarAsync(EntidadesAuditadas.Usuario, AcoesAuditoria.Atualizou, usuario.Id,
                "Atualizou os próprios dados de perfil", alteracoes);

            return await ToPerfilResponseAsync(usuario);
        }

        public async Task<UsuarioResponse?> AlterarRoleAsync(int usuarioId, string novaRole)
        {
            var usuario = await ObterDaEmpresaAsync(usuarioId);

            if (usuario is null)
                return null;

            if (usuario.Role == novaRole)
                return ToResponse(usuario);

            if (usuario.Role == Roles.Admin && usuario.Ativo && await SeriaUltimoAdminAtivoAsync())
                throw new InvalidOperationException("Não é possível alterar a role do único administrador ativo da empresa.");

            var roleAnterior = usuario.Role;

            usuario.Role = novaRole;
            RevogarSessao(usuario); // força novo login para o token refletir a role nova

            await repository.UpdateAsync(usuario);

            LogRoleDoUsuarioAlteradaPara(logger, usuarioId, novaRole);

            // Mudança de permissão é o evento mais consequente da trilha: é o que amplia
            // ou reduz o que alguém consegue fazer no sistema inteiro.
            await auditoria.RegistrarAsync(EntidadesAuditadas.Usuario, AcoesAuditoria.AlterouPermissao, usuario.Id,
                $"Alterou a permissão de {usuario.Nome} ({usuario.Email}) de {roleAnterior} para {novaRole}",
                new AlteracoesBuilder().Comparar("Permissão", roleAnterior, novaRole).Construir());

            return ToResponse(usuario);
        }

        public async Task<UsuarioResponse?> DefinirAtivoAsync(int usuarioId, bool ativo)
        {
            var usuario = await ObterDaEmpresaAsync(usuarioId);

            if (usuario is null)
                return null;

            if (usuario.Ativo == ativo)
                return ToResponse(usuario);

            if (!ativo && usuario.Role == Roles.Admin && await SeriaUltimoAdminAtivoAsync())
                throw new InvalidOperationException("Não é possível desativar o único administrador ativo da empresa.");

            usuario.Ativo = ativo;

            if (!ativo)
                RevogarSessao(usuario);

            await repository.UpdateAsync(usuario);

            LogUsuario(logger, usuarioId, ativo ? "reativado" : "desativado");

            await auditoria.RegistrarAsync(EntidadesAuditadas.Usuario,
                ativo ? AcoesAuditoria.Ativou : AcoesAuditoria.Desativou, usuario.Id,
                $"{(ativo ? "Reativou" : "Desativou")} o usuário {usuario.Nome} ({usuario.Email})");

            return ToResponse(usuario);
        }

        private async Task<Usuario?> ObterDaEmpresaAsync(int usuarioId)
        {
            var usuario = await repository.GetByIdAsync(usuarioId);
            return usuario is null || usuario.EmpresaId != currentUser.EmpresaId ? null : usuario;
        }

        private async Task<bool> SeriaUltimoAdminAtivoAsync()
            => await repository.ContarAdminsAtivosAsync(currentUser.EmpresaId) <= 1;

        private static void RevogarSessao(Usuario usuario)
        {
            usuario.RefreshTokenHash = null;
            usuario.RefreshTokenExpiraEm = null;
        }

        private async Task<PerfilResponse> ToPerfilResponseAsync(Usuario u)
        {
            var empresa = await empresaRepository.GetByIdAsync(u.EmpresaId);

            return new PerfilResponse
            {
                Id = u.Id,
                Nome = u.Nome,
                Email = u.Email,
                Role = u.Role,
                CPF = u.CPF,
                DataNascimento = u.DataNascimento,
                Ativo = u.Ativo,
                DataInclusao = u.DataInclusao,
                NomeEmpresa = empresa?.Nome ?? string.Empty,
                CnpjEmpresa = empresa?.CNPJ,
                RecebeResumoSemanal = u.RecebeResumoSemanal,
                ValidadeCnh = await documentoRepository.GetValidadeDaCnhAsync(u.EmpresaId, u.Id)
            };
        }

        private static UsuarioResponse ToResponse(Usuario u) => new()
        {
            Id = u.Id,
            Nome = u.Nome,
            Email = u.Email,
            Role = u.Role,
            CPF = u.CPF,
            DataNascimento = u.DataNascimento,
            Ativo = u.Ativo,
            DataInclusao = u.DataInclusao
        };

        private static readonly Action<ILogger, int, Exception?> _logUsuarioAtualizouOProprioPerfil =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Usuário {Id} atualizou o próprio perfil");
        private static void LogUsuarioAtualizouOProprioPerfil(ILogger logger, int id) => _logUsuarioAtualizouOProprioPerfil(logger, id, null);

        private static readonly Action<ILogger, int, string, Exception?> _logRoleDoUsuarioAlteradaPara =
            LoggerMessage.Define<int, string>(LogLevel.Information, default, "Role do usuário {Id} alterada para {Role}");
        private static void LogRoleDoUsuarioAlteradaPara(ILogger logger, int id, string role) => _logRoleDoUsuarioAlteradaPara(logger, id, role, null);

        private static readonly Action<ILogger, int, string, Exception?> _logUsuario =
            LoggerMessage.Define<int, string>(LogLevel.Information, default, "Usuário {Id} {Acao}");
        private static void LogUsuario(ILogger logger, int id, string acao) => _logUsuario(logger, id, acao, null);
    }
}

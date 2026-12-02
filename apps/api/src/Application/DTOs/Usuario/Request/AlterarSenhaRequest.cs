namespace Frota360.Application.DTOs.Usuario.Request
{
    /// <summary>
    /// Troca da senha pelo próprio usuário logado. O alvo vem do claim <c>sub</c>, nunca do corpo.
    /// </summary>
    public class AlterarSenhaRequest
    {
        public string SenhaAtual { get; set; } = string.Empty;
        public string NovaSenha { get; set; } = string.Empty;
        public string ConfirmacaoSenha { get; set; } = string.Empty;
    }
}

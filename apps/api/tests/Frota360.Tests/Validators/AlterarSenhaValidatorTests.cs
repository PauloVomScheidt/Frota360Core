using Frota360.Application.DTOs.Usuario.Request;
using Frota360.Application.Validators.Usuario;

namespace Frota360.Tests.Validators
{
    public class AlterarSenhaValidatorTests
    {
        private readonly AlterarSenhaValidator _validator = new();

        private static AlterarSenhaRequest Troca(string atual = "SenhaForte123", string nova = "NovaSenha456",
                                                 string? confirmacao = null) => new()
        {
            SenhaAtual = atual,
            NovaSenha = nova,
            ConfirmacaoSenha = confirmacao ?? nova
        };

        [Fact]
        public void Validar_ComDadosCorretos_DeveAceitar()
        {
            Assert.True(_validator.Validate(Troca()).IsValid);
        }

        [Fact]
        public void Validar_SemSenhaAtual_DeveRecusar()
        {
            Assert.Contains(_validator.Validate(Troca(atual: "")).Errors,
                e => e.ErrorMessage == "Informe a senha atual.");
        }

        [Fact]
        public void Validar_ConfirmacaoDiferente_DeveRecusar()
        {
            Assert.Contains(_validator.Validate(Troca(confirmacao: "OutraSenha789")).Errors,
                e => e.ErrorMessage == "A confirmação não confere com a nova senha.");
        }

        [Fact]
        public void Validar_NovaIgualAAtual_DeveRecusar()
        {
            Assert.Contains(_validator.Validate(Troca(nova: "SenhaForte123")).Errors,
                e => e.ErrorMessage == "A nova senha deve ser diferente da atual.");
        }

        [Theory]
        [InlineData("Ab1")]
        [InlineData("semmaiuscula1")]
        [InlineData("SemNumero")]
        public void Validar_NovaSenhaFraca_DeveRecusar(string nova)
        {
            Assert.False(_validator.Validate(Troca(nova: nova)).IsValid);
        }
    }
}

using Frota360.Application.DTOs.Documento.Request;
using Frota360.Application.UseCases.Documentos.Validator;

namespace Frota360.Tests.UseCases.Documentos
{
    public class DocumentoValidatorTests
    {
        private static bool Aceita(string tipo, int? veiculoId, int? motoristaId, DateTime? vencimento = null, string? descricao = null)
            => new CreateDocumentoValidator().Validate(new CreateDocumentoRequest
            {
                Tipo = tipo, VeiculoId = veiculoId, MotoristaId = motoristaId, Descricao = descricao,
                DataVencimento = vencimento ?? DateTime.Now.AddYears(1)
            }).IsValid;

        [Theory]
        [InlineData("Licenciamento", 5, null, true)]
        [InlineData("Seguro", 5, null, true)]
        [InlineData("Cnh", null, 41, true)]
        [InlineData("Outro", 5, null, true)]
        [InlineData("Outro", null, 41, true)]
        [InlineData("Licenciamento", null, 41, false)]
        [InlineData("Seguro", null, null, false)]
        [InlineData("Cnh", 5, null, false)]
        [InlineData("Outro", null, null, false)]
        [InlineData("Outro", 5, 41, false)]
        [InlineData("Licenciamento", 0, null, false)]
        [InlineData("Passaporte", 5, null, false)]
        [InlineData("0", 5, null, false)]
        public void Create_DeveExigirODonoQueOTipoPede(string tipo, int? veiculoId, int? motoristaId, bool aceita)
            => Assert.Equal(aceita, Aceita(tipo, veiculoId, motoristaId));

        [Fact]
        public void Vencimento_AceitaPassado_MasNaoAnoErrado()
        {
            Assert.True(Aceita("Seguro", 5, null, DateTime.Now.AddYears(-2)));
            Assert.False(Aceita("Seguro", 5, null, new DateTime(207, 1, 1)));
            Assert.False(Aceita("Seguro", 5, null, new DateTime(2207, 1, 1)));
            Assert.False(new UpdateDocumentoValidator().Validate(new UpdateDocumentoRequest()).IsValid);
        }

        [Fact]
        public void Descricao_DeveTerNoMaximo100Caracteres()
        {
            Assert.True(Aceita("Outro", 5, null, descricao: new string('a', 100)));
            Assert.False(Aceita("Outro", 5, null, descricao: new string('a', 101)));
        }
    }
}

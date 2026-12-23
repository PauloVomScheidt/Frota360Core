using Frota360.Application.UseCases.Documentos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Tests.UseCases.Documentos
{
    public class DocumentoMappingsTests
    {
        private static Documento DoVeiculo(int dias, bool ativo = true, int id = 1) => new()
        {
            Id = id, DataVencimento = DateTime.Now.Date.AddDays(dias), Veiculo = new Veiculo { Ativo = ativo }
        };

        private static Documento DaPessoa(string role, bool ativo) => new()
        {
            Tipo = TipoDocumento.Cnh, DataVencimento = DateTime.Now.Date.AddDays(-1), Motorista = new Usuario { Role = role, Ativo = ativo }
        };

        [Theory]
        [InlineData(-1, SituacaoDoDocumento.Vencido)]
        [InlineData(0, SituacaoDoDocumento.Vencendo)]
        [InlineData(30, SituacaoDoDocumento.Vencendo)]
        [InlineData(31, SituacaoDoDocumento.EmDia)]
        public void Situacao_DeveValerAteODiaDoVencimento(int dias, SituacaoDoDocumento esperada)
        {
            var resposta = DoVeiculo(dias).ToResponse();

            Assert.Equal(esperada.ToString(), resposta.Situacao);
            Assert.Equal(dias, resposta.DiasRestantes);
        }

        [Fact]
        public void Situacao_DeQuemSaiuDaOperacao_NaoGeraAviso()
        {
            Assert.Equal(SituacaoDoDocumento.SemAviso, DoVeiculo(-1, ativo: false).Situacao());
            Assert.Equal(SituacaoDoDocumento.SemAviso, DaPessoa(Roles.Operador, ativo: true).Situacao());
            Assert.Equal(SituacaoDoDocumento.SemAviso, DaPessoa(Roles.Motorista, ativo: false).Situacao());
            Assert.Equal(SituacaoDoDocumento.Vencido, DaPessoa(Roles.Motorista, ativo: true).Situacao());
        }

        [Fact]
        public void Resumir_DeveContarTudoELimitarOsUrgentes()
        {
            var documentos = Enumerable.Range(1, 8).Select(i => DoVeiculo(10 - 3 * i, id: i))
                .Append(DoVeiculo(90, id: 20)).Append(DoVeiculo(-50, ativo: false, id: 21)).ToList();

            var resumo = documentos.Resumir();

            Assert.Equal(5, resumo.Vencidos);
            Assert.Equal(3, resumo.Vencendo);
            Assert.Equal([8, 7, 6, 5, 4], resumo.Urgentes.Select(d => d.Id));
        }
    }
}

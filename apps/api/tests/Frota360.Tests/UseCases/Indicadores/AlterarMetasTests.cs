using Frota360.Application.Common;
using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores.Commands.AlterarMetas;
using Frota360.Application.UseCases.Indicadores.Validator;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    public class AlterarMetasTests
    {
        private readonly IEmpresaRepository _empresas = Substitute.For<IEmpresaRepository>();
        private readonly ICurrentUserService _usuario = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        public AlterarMetasTests()
        {
            _usuario.EmpresaId.Returns(7);
            _empresas.GetByIdAsync(7).Returns(new Empresa { Id = 7 });
        }

        private static AlterarMetasRequest Padrao() => new() { ManutencaoNoPrazo = 90, KmSemRota = 5, PrecoDoCombustivel = 3, UsoDaFrota = 70, CustoPorKm = 20 };

        private Task<bool> Alterar(AlterarMetasRequest request) => new AlterarMetasHandler(_empresas, _usuario, _auditoria).HandleAsync(new(request));

        [Fact]
        public async Task DeveGravarNaEmpresaDoUsuario_EAuditarSoOQueMudou()
        {
            var request = Padrao();
            request.UsoDaFrota = 60;
            await Alterar(request);

            await _empresas.Received(1).AlterarMetasAsync(7, Arg.Is<MetasDosIndicadores>(m =>
                m.ManutencaoNoPrazo == 90 && m.KmSemRota == 5 && m.PrecoDoCombustivel == 3 && m.UsoDaFrota == 60 && m.CustoPorKm == 20));
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Empresa, AcoesAuditoria.Atualizou, 7,
                "Alterou as metas dos indicadores", Arg.Is<IEnumerable<AlteracaoCampo>>(a => a.Single().Campo == "Uso da frota (%)"));
        }

        [Fact]
        public async Task Iguais_NaoGravaNemAudita()
        {
            await Alterar(Padrao());

            await _empresas.DidNotReceiveWithAnyArgs().AlterarMetasAsync(default, default!);
            Assert.Empty(_auditoria.ReceivedCalls());
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(100, true)]
        [InlineData(101, false)]
        public void Validator_AceitaDe1A100(int meta, bool valida)
        {
            var request = Padrao();
            request.CustoPorKm = meta;
            Assert.Equal(valida, new AlterarMetasValidator().Validate(request).IsValid);
        }
    }
}

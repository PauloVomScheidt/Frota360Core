using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Application.UseCases.Manutencoes.Commands.AgendarLote;
using Frota360.Application.UseCases.Manutencoes.Commands.RegistrarLoteRealizado;
using Frota360.Application.UseCases.Manutencoes.Queries.GetPreviaDoLote;
using Frota360.Application.UseCases.Manutencoes.Validator;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.Manutencoes
{
    public class LoteDeManutencoesTests
    {
        private static readonly DateTime Hoje = DateTime.Now.Date;

        private readonly IManutencaoRepository _repository = Substitute.For<IManutencaoRepository>();
        private readonly IVeiculoRepository _veiculoRepository = Substitute.For<IVeiculoRepository>();
        private readonly ITipoManutencaoRepository _tipoRepository = Substitute.For<ITipoManutencaoRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();
        private readonly List<Manutencao> _gravadas = [];
        private readonly List<Veiculo> _frota = [NovoVeiculo(1), NovoVeiculo(2), NovoVeiculo(3)];

        public LoteDeManutencoesTests()
        {
            _currentUser.EmpresaId.Returns(1);
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _veiculoRepository.ListarPorIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>())
                .Returns(ci => _frota.Where(v => ci.Arg<IReadOnlyCollection<int>>().Contains(v.Id)).ToList());
            _veiculoRepository.GetAllAsync(1).Returns(_frota);
            _repository.ListarPorIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>()).Returns([]);
            _repository.ListarPendentesAsync(1).Returns([]);
            _repository.ListarUltimasRealizadasAsync(1, 1).Returns([]);
            _repository.GravarLoteAsync(Arg.Do<IReadOnlyCollection<Manutencao>>(_gravadas.AddRange)).Returns(Task.CompletedTask);
        }

        private static Veiculo NovoVeiculo(int id, bool ativo = true) => new()
        {
            Id = id, EmpresaId = 1, NomeVeiculo = "Fit", MarcaVeiculo = "Honda", Placa = $"ABC1D0{id}", Quilometragem = 50_000, Ativo = ativo
        };

        private static TipoManutencao NovoTipo(int? km = 40_000, int? meses = null, bool ativo = true) => new()
        {
            Id = 1, EmpresaId = 1, Nome = "Troca de pneus", IntervaloKm = km, IntervaloMeses = meses, Ativo = ativo
        };

        private static Manutencao Pendente(int id, int veiculoId, int? km = 60_000, int tipoId = 1) => new()
        {
            Id = id, EmpresaId = 1, VeiculoId = veiculoId, TipoManutencaoId = tipoId, QuilometragemPrevista = km,
            Status = StatusManutencao.Pendente, Observacao = "original", Veiculo = NovoVeiculo(veiculoId)
        };

        private Task Agendar(AgendarLoteRequest request) =>
            new AgendarLoteHandler(_repository, _veiculoRepository, _tipoRepository, _currentUser, _auditoria,
                NullLogger<AgendarLoteHandler>.Instance).HandleAsync(new AgendarLoteCommand(request));

        private Task<Application.DTOs.Manutencao.Response.LoteDeManutencoesResponse> Registrar(RegistrarLoteRealizadoRequest request) =>
            new RegistrarLoteRealizadoHandler(_repository, _veiculoRepository, _tipoRepository, _currentUser, _auditoria,
                NullLogger<RegistrarLoteRealizadoHandler>.Instance).HandleAsync(new RegistrarLoteRealizadoCommand(request));

        private static AgendarLoteRequest Agendamento(params (int Veiculo, int? Km)[] itens) => new()
        {
            TipoManutencaoId = 1,
            DataPrevista = Hoje.AddDays(30),
            Itens = [.. itens.Select(i => new AgendamentoDoLoteRequest { VeiculoId = i.Veiculo, QuilometragemPrevista = i.Km })]
        };

        private static RegistrarLoteRealizadoRequest Realizadas(params RealizadaDoLoteRequest[] itens) => new()
        {
            TipoManutencaoId = 1, DataRealizacao = Hoje, Itens = [.. itens]
        };

        private static RealizadaDoLoteRequest Item(int veiculo, int km = 51_000, int? manutencao = null, ProximaManutencaoRequest? proxima = null) => new()
        {
            VeiculoId = veiculo, QuilometragemRealizada = km, ManutencaoId = manutencao, Proxima = proxima
        };

        private async Task NadaFoiGravado()
        {
            await _repository.DidNotReceiveWithAnyArgs().GravarLoteAsync(default!);
            Assert.Empty(_auditoria.ReceivedCalls());
            Assert.All(_frota, v => Assert.Equal(50_000, v.Quilometragem));
        }

        [Fact]
        public async Task Agendar_DeveCriarUmaPendentePorVeiculoNaEmpresaEAuditarCadaUma()
        {
            await Agendar(Agendamento((1, 80_000), (2, 90_000)));

            Assert.Equal([(1, (int?)80_000), (2, 90_000)], _gravadas.Select(m => (m.VeiculoId, m.QuilometragemPrevista)));
            Assert.All(_gravadas, m =>
            {
                Assert.Equal((1, StatusManutencao.Pendente, (DateTime?)Hoje.AddDays(30)), (m.EmpresaId, m.Status, m.DataPrevista));
                Assert.NotEqual(default, m.DataInclusao);
            });
            await _auditoria.Received(2).RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou,
                Arg.Any<int?>(), Arg.Is<string>(d => d.Contains("em lote")), Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Agendar_ItemRecusado_DeveDizerAPlacaENaoGravarNada()
        {
            var semKm = await Assert.ThrowsAsync<InvalidOperationException>(() => Agendar(Agendamento((1, 80_000), (2, null))));
            Assert.StartsWith("ABC1D02: ", semKm.Message);

            _repository.ListarPendentesAsync(1).Returns([Pendente(7, 2, 90_000)]);
            var duplicada = await Assert.ThrowsAsync<InvalidOperationException>(() => Agendar(Agendamento((1, 80_000), (2, 90_000))));
            Assert.StartsWith("ABC1D02: Já existe", duplicada.Message);

            await NadaFoiGravado();
        }

        [Fact]
        public async Task Agendar_VeiculoOuTipoInvalido_DeveRecusar()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Agendar(Agendamento((99, 80_000))));

            _frota[1].Ativo = false;
            var inativo = await Assert.ThrowsAsync<InvalidOperationException>(() => Agendar(Agendamento((2, 80_000))));
            Assert.Contains("ABC1D02", inativo.Message);

            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo(ativo: false));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Agendar(Agendamento((1, 80_000))));

            _tipoRepository.GetByIdAsync(1, 1).Returns((TipoManutencao?)null);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Agendar(Agendamento((1, 80_000))));

            await NadaFoiGravado();
        }

        [Fact]
        public async Task Registrar_DeveConcluirAPendenteIndicadaECriarARealizadaDosDemais()
        {
            var pendente = Pendente(7, 1);
            _repository.ListarPorIdsAsync(1, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Single() == 7)).Returns([pendente]);
            _repository.ListarPendentesAsync(1).Returns([Pendente(7, 1)]);
            var request = Realizadas(Item(1, 51_000, manutencao: 7), Item(2, 40_000));
            request.ValorTotal = 100.01m;

            var resposta = await Registrar(request);

            Assert.Equal((2, 0), (resposta.Quantidade, resposta.ProximasAgendadas));
            Assert.Equal((StatusManutencao.Realizada, (int?)51_000, (DateTime?)Hoje, (decimal?)50.01m, "original"),
                (pendente.Status, pendente.QuilometragemRealizada, pendente.DataRealizacao, pendente.Custo, pendente.Observacao));

            var criada = Assert.Single(_gravadas);
            Assert.Equal((1, 2, StatusManutencao.Realizada, (int?)40_000, (decimal?)50m, (int?)null),
                (criada.EmpresaId, criada.VeiculoId, criada.Status, criada.QuilometragemRealizada, criada.Custo, criada.QuilometragemPrevista));

            Assert.Equal([51_000, 50_000, 50_000], _frota.Select(v => v.Quilometragem));
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Concluiu, 7,
                Arg.Any<string>(), Arg.Any<IEnumerable<AlteracaoCampo>?>());
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, Arg.Any<int?>(),
                Arg.Is<string>(d => d.Contains("já realizada")), Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Registrar_ComProxima_DeveAgendarMesmoComKmIgualAoDaPendenteConcluida()
        {
            _repository.ListarPorIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>()).Returns([Pendente(7, 1, 91_000)]);
            _repository.ListarPendentesAsync(1).Returns([Pendente(7, 1, 91_000)]);

            var resposta = await Registrar(Realizadas(Item(1, 51_000, 7, new() { QuilometragemPrevista = 91_000 })));

            Assert.Equal(1, resposta.ProximasAgendadas);
            var proxima = Assert.Single(_gravadas);
            Assert.Equal((StatusManutencao.Pendente, (int?)91_000, (decimal?)null), (proxima.Status, proxima.QuilometragemPrevista, proxima.Custo));
        }

        [Fact]
        public async Task Registrar_PendenteQueNaoServe_DeveRecusarSemGravar()
        {
            var realizada = Pendente(8, 1);
            realizada.Status = StatusManutencao.Realizada;

            foreach (var retorno in new Manutencao[][] { [], [Pendente(8, 2)], [Pendente(8, 1, tipoId: 5)], [realizada] })
            {
                _repository.ListarPorIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>()).Returns(retorno);
                var erro = await Assert.ThrowsAsync<InvalidOperationException>(() => Registrar(Realizadas(Item(2), Item(1, manutencao: 8))));
                Assert.StartsWith("ABC1D01: ", erro.Message);
            }

            await NadaFoiGravado();
        }

        [Fact]
        public async Task Registrar_ProximaInvalida_DeveRecusarSemGravar()
        {
            _repository.ListarPendentesAsync(1).Returns([Pendente(9, 1, 91_000)]);

            foreach (var proxima in new ProximaManutencaoRequest[]
            {
                new() { QuilometragemPrevista = 51_000 },
                new() { QuilometragemPrevista = 95_000, DataPrevista = Hoje },
                new() { DataPrevista = Hoje.AddDays(90) },
                new() { QuilometragemPrevista = 91_000 }
            })
            {
                var erro = await Assert.ThrowsAsync<InvalidOperationException>(() => Registrar(Realizadas(Item(1, proxima: proxima))));
                Assert.StartsWith("ABC1D01: ", erro.Message);
            }

            await NadaFoiGravado();
        }

        [Fact]
        public async Task FalhaInesperada_DevePropagar()
        {
            _repository.GravarLoteAsync(Arg.Any<IReadOnlyCollection<Manutencao>>()).Returns(Task.FromException(new TimeoutException()));

            await Assert.ThrowsAsync<TimeoutException>(() => Agendar(Agendamento((1, 80_000))));
            await Assert.ThrowsAsync<TimeoutException>(() => Registrar(Realizadas(Item(1))));
        }

        [Fact]
        public async Task Previa_DeveTrazerSoAtivosComUltimaEPendentesDoTipoPorUrgencia()
        {
            _frota[2].Ativo = false;
            _repository.ListarPendentesAsync(1).Returns([Pendente(5, 1, 90_000), Pendente(6, 1, 50_100), Pendente(4, 1, 50_050, tipoId: 9)]);
            _repository.ListarUltimasRealizadasAsync(1, 1).Returns(
                [new Manutencao { VeiculoId = 2, QuilometragemRealizada = 10_000, DataRealizacao = Hoje }]);

            var previa = await new GetPreviaDoLoteHandler(_repository, _veiculoRepository, _currentUser).HandleAsync(new GetPreviaDoLoteQuery(1));

            Assert.Equal([1, 2], previa.Select(p => p.VeiculoId));
            Assert.Equal([6, 5], previa[0].Pendentes.Select(p => p.Id));
            Assert.Null(previa[0].Ultima);
            Assert.Equal(10_000, previa[1].Ultima!.QuilometragemRealizada);
            Assert.Empty(previa[1].Pendentes);
        }

        [Theory]
        [InlineData(1000, 3, new[] { 333.34, 333.33, 333.33 })]
        [InlineData(0.02, 3, new[] { 0.01, 0.01, 0 })]
        [InlineData(1200, 2, new double[] { 600, 600 })]
        public void DividirNota_DeveSomarExatamenteONota(double total, int partes, double[] esperado)
            => Assert.Equal(esperado.Select(v => (decimal?)(decimal)v), RegrasDeLote.DividirNota((decimal)total, partes));

        [Fact]
        public void DividirNota_SemValor_DeveDeixarTodosSemCusto()
            => Assert.Equal([null, null], RegrasDeLote.DividirNota(null, 2));

        [Fact]
        public void Validators_DevemAceitarOLoteValidoERecusarOsInvalidos()
        {
            var agendar = new AgendarLoteValidator();
            var registrar = new RegistrarLoteRealizadoValidator();

            Assert.True(agendar.Validate(Agendamento((1, 80_000), (2, null))).IsValid);
            Assert.True(registrar.Validate(Realizadas(Item(1), Item(2, proxima: new() { DataPrevista = Hoje.AddDays(1) }))).IsValid);

            Assert.False(agendar.Validate(Agendamento()).IsValid);
            Assert.False(agendar.Validate(Agendamento((1, 80_000), (1, 90_000))).IsValid);
            Assert.False(agendar.Validate(Agendamento((1, 0))).IsValid);
            Assert.False(agendar.Validate(Agendamento([.. Enumerable.Range(1, 201).Select(i => (i, (int?)80_000))])).IsValid);

            Assert.False(registrar.Validate(Realizadas()).IsValid);
            Assert.False(registrar.Validate(Realizadas(Item(1, km: 0))).IsValid);
            Assert.False(registrar.Validate(Realizadas(Item(1, proxima: new() { QuilometragemPrevista = 2_000_001 }))).IsValid);

            var futura = Realizadas(Item(1));
            futura.DataRealizacao = Hoje.AddDays(2);
            Assert.False(registrar.Validate(futura).IsValid);

            var negativa = Realizadas(Item(1));
            negativa.ValorTotal = -1;
            Assert.False(registrar.Validate(negativa).IsValid);
        }
    }
}

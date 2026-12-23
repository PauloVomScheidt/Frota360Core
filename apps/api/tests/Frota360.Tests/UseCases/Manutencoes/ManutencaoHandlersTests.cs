using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Manutencoes.Commands.ConcluirManutencao;
using Frota360.Application.UseCases.Manutencoes.Commands.CorrigirConclusao;
using Frota360.Application.UseCases.Manutencoes.Commands.CreateManutencao;
using Frota360.Application.UseCases.Manutencoes.Commands.DeleteManutencao;
using Frota360.Application.UseCases.Manutencoes.Commands.UpdateManutencao;
using Frota360.Application.UseCases.Manutencoes.Queries.GetAllManutencoes;
using Frota360.Application.UseCases.Manutencoes.Queries.GetResumoManutencoes;
using Frota360.Application.UseCases.Manutencoes.Queries.GetManutencaoById;
using Frota360.Application.UseCases.Manutencoes.Queries.GetUltimaManutencao;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.Manutencoes
{
    public class ManutencaoHandlersTests
    {
        private readonly IManutencaoRepository _repository = Substitute.For<IManutencaoRepository>();
        private readonly IVeiculoRepository _veiculoRepository = Substitute.For<IVeiculoRepository>();
        private readonly ITipoManutencaoRepository _tipoRepository = Substitute.For<ITipoManutencaoRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        public ManutencaoHandlersTests()
        {
            _currentUser.EmpresaId.Returns(1);
        }

        private static Veiculo NovoVeiculo(int id = 1, int quilometragem = 50_000) => new()
        {
            Id = id,
            EmpresaId = 1,
            NomeVeiculo = "Fit",
            MarcaVeiculo = "Honda",
            Placa = "ABC1D23",
            Quilometragem = quilometragem
        };

        private static TipoManutencao NovoTipo(int id = 1, bool ativo = true) => new()
        {
            Id = id,
            EmpresaId = 1,
            Nome = "Troca de óleo",
            IntervaloKm = 10_000,
            Ativo = ativo
        };

        private static Manutencao NovaManutencao(int id = 1,
                                                 StatusManutencao status = StatusManutencao.Pendente,
                                                 int quilometragemPrevista = 60_000,
                                                 int quilometragemVeiculo = 50_000) => new()
        {
            Id = id,
            EmpresaId = 1,
            VeiculoId = 1,
            TipoManutencaoId = 1,
            QuilometragemPrevista = quilometragemPrevista,
            Status = status,
            DataInclusao = new DateTime(2026, 1, 1),
            Veiculo = NovoVeiculo(quilometragem: quilometragemVeiculo),
            Tipo = NovoTipo()
        };

        private CreateManutencaoHandler CreateHandler() =>
            new(_repository, _veiculoRepository, _tipoRepository, _currentUser, _auditoria, NullLogger<CreateManutencaoHandler>.Instance);

        private UpdateManutencaoHandler UpdateHandler() =>
            new(_repository, _veiculoRepository, _tipoRepository, _currentUser, _auditoria, NullLogger<UpdateManutencaoHandler>.Instance);

        private ConcluirManutencaoHandler ConcluirHandler() =>
            new(_repository, _veiculoRepository, _currentUser, _auditoria, NullLogger<ConcluirManutencaoHandler>.Instance);

        [Fact]
        public async Task Create_DevePersistirEscopadoNaEmpresaEMapearResposta()
        {
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _repository.AddAsync(Arg.Any<Manutencao>()).Returns(ci =>
            {
                var m = ci.Arg<Manutencao>();
                m.Id = 9;
                return m;
            });

            var request = new CreateManutencaoRequest
            {
                VeiculoId = 1,
                TipoManutencaoId = 1,
                QuilometragemPrevista = 60_000
            };

            var resposta = await CreateHandler().HandleAsync(new CreateManutencaoCommand(request));

            Assert.Equal(9, resposta.Id);
            Assert.Equal("Pendente", resposta.Status);
            Assert.Equal("Troca de óleo", resposta.TipoManutencaoNome);
            Assert.Equal("ABC1D23", resposta.VeiculoPlaca);
            Assert.Equal(10_000, resposta.KmRestantes);
            Assert.False(resposta.Atrasada);
            await _repository.Received(1).AddAsync(Arg.Is<Manutencao>(m => m.EmpresaId == 1 && m.DataInclusao != default));
        }

        [Fact]
        public async Task Create_QuandoVeiculoEDeOutraEmpresa_NaoDevePersistir()
        {
            // Repositório escopado por empresa não devolve o veículo alheio, mesmo com o id correto no corpo.
            _veiculoRepository.GetByIdAsync(42, 1).Returns((Veiculo?)null);
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());

            var request = new CreateManutencaoRequest { VeiculoId = 42, TipoManutencaoId = 1, QuilometragemPrevista = 60_000 };

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateHandler().HandleAsync(new CreateManutencaoCommand(request)));

            await _repository.DidNotReceive().AddAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Create_QuandoTipoEstaInativo_NaoDevePersistir()
        {
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo(ativo: false));

            var request = new CreateManutencaoRequest { VeiculoId = 1, TipoManutencaoId = 1, QuilometragemPrevista = 60_000 };

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateHandler().HandleAsync(new CreateManutencaoCommand(request)));

            await _repository.DidNotReceive().AddAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Create_QuandoJaExisteAgendamentoIgualPendente_NaoDevePersistir()
        {
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _repository.ExisteDuplicadaAsync(1, 1, 1, 60_000, null).Returns(true);

            var request = new CreateManutencaoRequest { VeiculoId = 1, TipoManutencaoId = 1, QuilometragemPrevista = 60_000 };

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateHandler().HandleAsync(new CreateManutencaoCommand(request)));

            await _repository.DidNotReceive().AddAsync(Arg.Any<Manutencao>());
        }

        [Theory]
        [InlineData(null, 24, false, true, true)]
        [InlineData(null, 24, true, false, false)]
        [InlineData(null, 24, true, true, true)]
        [InlineData(10_000, null, true, false, true)]
        [InlineData(10_000, null, false, true, false)]
        [InlineData(10_000, 6, true, true, true)]
        [InlineData(10_000, 6, true, false, false)]
        [InlineData(10_000, 6, false, true, false)]
        [InlineData(null, null, true, false, true)]
        [InlineData(null, null, false, true, true)]
        [InlineData(null, null, false, false, false)]
        public async Task Create_DeveExigirOVencimentoQueOTipoPede(int? intervaloKm, int? intervaloMeses, bool comKm, bool comPrazo, bool aceita)
        {
            var tipo = NovoTipo();
            (tipo.IntervaloKm, tipo.IntervaloMeses) = (intervaloKm, intervaloMeses);
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(tipo);
            _repository.AddAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());

            var erro = await Record.ExceptionAsync(() => CreateHandler().HandleAsync(new CreateManutencaoCommand(new CreateManutencaoRequest
            {
                VeiculoId = 1,
                TipoManutencaoId = 1,
                QuilometragemPrevista = comKm ? 60_000 : null,
                DataPrevista = comPrazo ? DateTime.Now.Date.AddMonths(6) : null
            })));

            if (aceita)
                Assert.Null(erro);
            else
                Assert.IsType<InvalidOperationException>(erro);
            await _repository.Received(aceita ? 1 : 0).AddAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Create_SoComPrazo_DeveAuditarOPrazo()
        {
            var bateria = NovoTipo();
            (bateria.Nome, bateria.IntervaloKm, bateria.IntervaloMeses) = ("Troca de bateria", null, 24);
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(bateria);
            _repository.AddAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());

            var resposta = await CreateHandler().HandleAsync(new CreateManutencaoCommand(new CreateManutencaoRequest
            {
                VeiculoId = 1,
                TipoManutencaoId = 1,
                DataPrevista = new DateTime(2028, 1, 3)
            }));

            Assert.Null(resposta.QuilometragemPrevista);
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, Arg.Any<int?>(),
                "Agendou Troca de bateria para o veículo ABC1D23 até 03/01/2028", Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Update_TirandoOKmQueOTipoPede_DeveRecusar()
        {
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5));
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());

            await Assert.ThrowsAsync<InvalidOperationException>(() => UpdateHandler().HandleAsync(new UpdateManutencaoCommand(5,
                new UpdateManutencaoRequest { VeiculoId = 1, TipoManutencaoId = 1, DataPrevista = DateTime.Now.Date.AddDays(30) })));

            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Update_QuandoNaoExiste_DeveRetornarNull()
        {
            _repository.GetByIdAsync(99, 1).Returns((Manutencao?)null);

            var resposta = await UpdateHandler().HandleAsync(
                new UpdateManutencaoCommand(99, new UpdateManutencaoRequest()));

            Assert.Null(resposta);
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Update_QuandoJaRealizada_NaoDeveAlterarHistorico()
        {
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5, StatusManutencao.Realizada));

            var request = new UpdateManutencaoRequest { VeiculoId = 1, TipoManutencaoId = 1, QuilometragemPrevista = 70_000 };

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => UpdateHandler().HandleAsync(new UpdateManutencaoCommand(5, request)));

            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Update_QuandoPendente_DeveReplanejar()
        {
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5));
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _repository.UpdateAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());

            var request = new UpdateManutencaoRequest { VeiculoId = 1, TipoManutencaoId = 1, QuilometragemPrevista = 70_000 };

            var resposta = await UpdateHandler().HandleAsync(new UpdateManutencaoCommand(5, request));

            Assert.NotNull(resposta);
            Assert.Equal(70_000, resposta!.QuilometragemPrevista);
            Assert.Equal(20_000, resposta.KmRestantes);
            await _repository.Received(1).UpdateAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Concluir_DeveRegistrarExecucaoEAvancarOdometroDoVeiculo()
        {
            var veiculo = NovoVeiculo(quilometragem: 59_000);
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5));
            _repository.UpdateAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());
            _veiculoRepository.GetByIdAsync(1, 1).Returns(veiculo);

            var request = new ConcluirManutencaoRequest
            {
                QuilometragemRealizada = 61_230,
                DataRealizacao = new DateTime(2026, 3, 12),
                Custo = 380m
            };

            var resposta = await ConcluirHandler().HandleAsync(new ConcluirManutencaoCommand(5, request));

            Assert.NotNull(resposta);
            Assert.Equal("Realizada", resposta!.Status);
            Assert.Equal(61_230, resposta.QuilometragemRealizada);
            Assert.Equal(380m, resposta.Custo);
            Assert.Null(resposta.KmRestantes);
            Assert.False(resposta.Atrasada);
            Assert.Equal(61_230, veiculo.Quilometragem);
            await _veiculoRepository.Received(1).UpdateAsync(veiculo);
        }

        [Fact]
        public async Task Concluir_QuandoKmInformadoEMenorQueOAtual_NaoDeveRetroagirOdometro()
        {
            var veiculo = NovoVeiculo(quilometragem: 70_000);
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5));
            _repository.UpdateAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());
            _veiculoRepository.GetByIdAsync(1, 1).Returns(veiculo);

            var request = new ConcluirManutencaoRequest
            {
                QuilometragemRealizada = 61_230,
                DataRealizacao = new DateTime(2026, 3, 12)
            };

            await ConcluirHandler().HandleAsync(new ConcluirManutencaoCommand(5, request));

            Assert.Equal(70_000, veiculo.Quilometragem);
            await _veiculoRepository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Concluir_QuandoJaConcluida_DeveRecusar()
        {
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5, StatusManutencao.Realizada));

            var request = new ConcluirManutencaoRequest { QuilometragemRealizada = 61_230, DataRealizacao = DateTime.Now };

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => ConcluirHandler().HandleAsync(new ConcluirManutencaoCommand(5, request)));

            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Concluir_QuandoNaoExiste_DeveRetornarNull()
        {
            _repository.GetByIdAsync(99, 1).Returns((Manutencao?)null);

            var resposta = await ConcluirHandler().HandleAsync(
                new ConcluirManutencaoCommand(99, new ConcluirManutencaoRequest()));

            Assert.Null(resposta);
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
        }

        private static ConcluirManutencaoRequest ConclusaoComProxima(int kmProxima = 71_230) => new()
        {
            QuilometragemRealizada = 61_230,
            DataRealizacao = new DateTime(2026, 3, 12),
            Proxima = new ProximaManutencaoRequest { QuilometragemPrevista = kmProxima, DataPrevista = new DateTime(2026, 9, 12) }
        };

        [Fact]
        public async Task Concluir_ComProxima_DeveGravarAsDuasJuntasEAuditarCadaUma()
        {
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5));
            _repository.ConcluirEAgendarAsync(Arg.Any<Manutencao>(), Arg.Any<Manutencao>()).Returns(ci =>
            {
                ci.ArgAt<Manutencao>(1).Id = 6;
                return ci.ArgAt<Manutencao>(0);
            });
            _veiculoRepository.GetByIdAsync(1, 1).Returns(NovoVeiculo());

            var resposta = await ConcluirHandler().HandleAsync(new ConcluirManutencaoCommand(5, ConclusaoComProxima()));

            Assert.Equal("Realizada", resposta!.Status);
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
            await _repository.Received(1).ConcluirEAgendarAsync(
                Arg.Is<Manutencao>(m => m.Id == 5 && m.Status == StatusManutencao.Realizada),
                Arg.Is<Manutencao>(m => m.EmpresaId == 1 && m.VeiculoId == 1 && m.TipoManutencaoId == 1
                    && m.Status == StatusManutencao.Pendente
                    && m.QuilometragemPrevista == 71_230 && m.DataPrevista == new DateTime(2026, 9, 12)));
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Concluiu, 5,
                Arg.Any<string>(), Arg.Any<IEnumerable<AlteracaoCampo>?>());
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, 6,
                Arg.Any<string>(), Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Theory]
        [InlineData("duplicada")]
        [InlineData("tipo exige prazo")]
        [InlineData("tipo inativo")]
        [InlineData("veículo inativo")]
        public async Task Concluir_QuandoAProximaNaoPodeSerAgendada_NaoDeveConcluir(string motivo)
        {
            var pendente = NovaManutencao(5);
            pendente.Tipo!.Ativo = motivo != "tipo inativo";
            pendente.Veiculo!.Ativo = motivo != "veículo inativo";
            pendente.Tipo.IntervaloMeses = 6;
            var request = ConclusaoComProxima();
            if (motivo == "tipo exige prazo")
                request.Proxima!.DataPrevista = null;
            _repository.GetByIdAsync(5, 1).Returns(pendente);
            _repository.ExisteDuplicadaAsync(1, 1, 1, 71_230, 5).Returns(motivo == "duplicada");

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                ConcluirHandler().HandleAsync(new ConcluirManutencaoCommand(5, request)));

            Assert.Equal(StatusManutencao.Pendente, pendente.Status);
            await _repository.DidNotReceive().ConcluirEAgendarAsync(Arg.Any<Manutencao>(), Arg.Any<Manutencao>());
            await _veiculoRepository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Create_ComVeiculoInativo_DeveRecusar()
        {
            var inativo = NovoVeiculo();
            inativo.Ativo = false;
            _veiculoRepository.GetByIdAsync(1, 1).Returns(inativo);
            _tipoRepository.GetByIdAsync(1, 1).Returns(NovoTipo());

            await Assert.ThrowsAsync<InvalidOperationException>(() => CreateHandler().HandleAsync(new CreateManutencaoCommand(
                new CreateManutencaoRequest { VeiculoId = 1, TipoManutencaoId = 1, QuilometragemPrevista = 60_000 })));

            await _repository.DidNotReceive().AddAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task GetUltima_DeveEscoparNaEmpresaEDevolverKmEData()
        {
            var feita = NovaManutencao(5);
            feita.QuilometragemRealizada = 10_300;
            feita.DataRealizacao = new DateTime(2026, 3, 12);
            _repository.GetUltimaRealizadaAsync(1, 3, 4).Returns(feita);
            var handler = new GetUltimaManutencaoHandler(_repository, _currentUser);

            var ultima = await handler.HandleAsync(new GetUltimaManutencaoQuery(3, 4));

            Assert.Equal(10_300, ultima!.QuilometragemRealizada);
            Assert.Equal(new DateTime(2026, 3, 12), ultima.DataRealizacao);
            Assert.Null(await handler.HandleAsync(new GetUltimaManutencaoQuery(3, 99)));
        }

        private CorrigirConclusaoHandler CorrigirHandler() =>
            new(_repository, _veiculoRepository, _currentUser, _auditoria, NullLogger<CorrigirConclusaoHandler>.Instance);

        private (Manutencao Manutencao, Veiculo Veiculo) PrepararConcluida()
        {
            var veiculo = NovoVeiculo(quilometragem: 61_230);
            var concluida = NovaManutencao(5, StatusManutencao.Realizada);
            concluida.QuilometragemRealizada = 61_230;
            concluida.DataRealizacao = new DateTime(2026, 3, 12);
            concluida.Observacao = "Trocado filtro junto";

            _repository.GetByIdAsync(5, 1).Returns(concluida);
            _repository.UpdateAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());
            _veiculoRepository.GetByIdAsync(1, 1).Returns(veiculo);
            return (concluida, veiculo);
        }

        private static ConcluirManutencaoRequest Correcao(int km = 61_230, decimal? custo = null, string? observacao = "Trocado filtro junto") => new()
        {
            QuilometragemRealizada = km,
            DataRealizacao = new DateTime(2026, 3, 12),
            Custo = custo,
            Observacao = observacao
        };

        [Fact]
        public async Task CorrigirConclusao_InformandoOCustoQueFaltava_DeveGravarEAuditarSoOCusto()
        {
            PrepararConcluida();

            var resposta = await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao(custo: 380m)));

            Assert.Equal("Realizada", resposta!.Status);
            Assert.Equal(380m, resposta.Custo);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.Manutencao, AcoesAuditoria.Atualizou, 5, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>>(a => a.Count() == 1 && a.Single().Campo == "Custo" && a.Single().De == null && a.Single().Para == "380"));
        }

        [Fact]
        public async Task CorrigirConclusao_ComKmMaior_DeveAvancarEAuditarOOdometro()
        {
            var (_, veiculo) = PrepararConcluida();

            await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao(km: 62_000)));

            Assert.Equal(62_000, veiculo.Quilometragem);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.Manutencao, AcoesAuditoria.Atualizou, 5, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>>(a => a.Any(c =>
                    c.Campo == "Odômetro do veículo ABC1D23" && c.De == "61230" && c.Para == "62000")));
        }

        [Fact]
        public async Task CorrigirConclusao_ComKmMenor_NaoDeveReduzirOOdometro()
        {
            var (concluida, veiculo) = PrepararConcluida();

            await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao(km: 60_000)));

            Assert.Equal(60_000, concluida.QuilometragemRealizada);
            Assert.Equal(61_230, veiculo.Quilometragem);
            await _veiculoRepository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task CorrigirConclusao_NoMesmoDia_DevePreservarAHoraENaoAuditarAData()
        {
            var (concluida, _) = PrepararConcluida();
            concluida.DataRealizacao = new DateTime(2026, 3, 12, 15, 0, 50);

            await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao(custo: 380m)));

            Assert.Equal(new DateTime(2026, 3, 12, 15, 0, 50), concluida.DataRealizacao);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.Manutencao, AcoesAuditoria.Atualizou, 5, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>>(a => a.Single().Campo == "Custo"));
        }

        [Fact]
        public async Task CorrigirConclusao_ComOutraData_DeveGravarEAuditarAData()
        {
            var (concluida, _) = PrepararConcluida();
            var request = Correcao();
            request.DataRealizacao = new DateTime(2026, 3, 10);

            await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, request));

            Assert.Equal(new DateTime(2026, 3, 10), concluida.DataRealizacao);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.Manutencao, AcoesAuditoria.Atualizou, 5, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>>(a => a.Single().Campo == "Data de realização"));
        }

        [Fact]
        public async Task CorrigirConclusao_ComObservacaoVazia_DeveApagarAAtual()
        {
            var (concluida, _) = PrepararConcluida();

            await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao(observacao: " ")));

            Assert.Null(concluida.Observacao);
        }

        [Theory]
        [InlineData(StatusManutencao.Pendente)]
        [InlineData(StatusManutencao.Cancelada)]
        public async Task CorrigirConclusao_QuandoNaoConcluida_DeveRecusar(StatusManutencao status)
        {
            _repository.GetByIdAsync(5, 1).Returns(NovaManutencao(5, status));

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao())));

            Assert.Equal("Só é possível corrigir uma manutenção concluída.", ex.Message);
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task CorrigirConclusao_DeOutraEmpresa_DeveRetornarNullSemAuditar()
        {
            _repository.GetByIdAsync(5, 1).Returns((Manutencao?)null);

            Assert.Null(await CorrigirHandler().HandleAsync(new CorrigirConclusaoCommand(5, Correcao())));

            await _repository.Received(1).GetByIdAsync(5, 1);
            Assert.Empty(_auditoria.ReceivedCalls());
        }

        [Fact]
        public async Task GetAll_DeveRepassarFiltrosEMapear()
        {
            _repository.ConsultarAsync(1, Arg.Is<FiltroManutencao>(f =>
                    f.VeiculoId == 1 && f.Status == StatusManutencao.Pendente))
                .Returns((new[] { NovaManutencao(1), NovaManutencao(2) }, 2));

            var handler = new GetAllManutencoesHandler(_repository, _currentUser, NullLogger<GetAllManutencoesHandler>.Instance);

            var resposta = await handler.HandleAsync(new GetAllManutencoesQuery(
                ConsultaManutencao(veiculoId: 1, status: StatusManutencao.Pendente)));

            Assert.Equal(2, resposta.Itens.Count());
            Assert.Equal(2, resposta.Total);
        }

        [Fact]
        public async Task GetAll_DeveRepassarOPeriodoAoRepositorio()
        {
            var de = new DateTime(2026, 8, 1);
            var ate = new DateTime(2026, 8, 11);

            ConsultaManutencaoVazia();

            var handler = new GetAllManutencoesHandler(_repository, _currentUser, NullLogger<GetAllManutencoesHandler>.Instance);

            await handler.HandleAsync(new GetAllManutencoesQuery(ConsultaManutencao(de: de, ate: ate)));

            await _repository.Received(1).ConsultarAsync(1,
                Arg.Is<FiltroManutencao>(f => f.De == de && f.Ate == ate));
        }

        [Fact]
        public async Task GetAll_DeveRepassarAPaginacaoEEcoarNaResposta()
        {
            ConsultaManutencaoVazia();

            var handler = new GetAllManutencoesHandler(_repository, _currentUser, NullLogger<GetAllManutencoesHandler>.Instance);

            var pagina = await handler.HandleAsync(new GetAllManutencoesQuery(
                ConsultaManutencao(pagina: 4, tamanhoPagina: 10)));

            await _repository.Received(1).ConsultarAsync(1,
                Arg.Is<FiltroManutencao>(f => f.Pagina == 4 && f.TamanhoPagina == 10));
            Assert.Equal(4, pagina.Pagina);
            Assert.Equal(10, pagina.TamanhoPagina);
        }

        private static ConsultarManutencoesRequest ConsultaManutencao(int pagina = 1, int tamanhoPagina = 15,
            int? veiculoId = null, StatusManutencao? status = null, DateTime? de = null, DateTime? ate = null) => new()
        {
            Pagina = pagina,
            TamanhoPagina = tamanhoPagina,
            VeiculoId = veiculoId,
            Status = status,
            De = de,
            Ate = ate
        };

        private void ConsultaManutencaoVazia() =>
            _repository.ConsultarAsync(Arg.Any<int>(), Arg.Any<FiltroManutencao>())
                .Returns((Array.Empty<Manutencao>(), 0));

        /// <summary>
        /// Intervalo invertido devolveria lista vazia sem explicar o porquê — vira 422 com
        /// o texto que a tela mostra ao usuário.
        /// </summary>
        [Fact]
        public async Task GetAll_ComPeriodoInvertido_DeveLancar()
        {
            var handler = new GetAllManutencoesHandler(_repository, _currentUser, NullLogger<GetAllManutencoesHandler>.Instance);

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                handler.HandleAsync(new GetAllManutencoesQuery(ConsultaManutencao(
                    de: new DateTime(2026, 8, 11), ate: new DateTime(2026, 8, 1)))));

            Assert.Equal("A data final do período não pode ser anterior à inicial.", erro.Message);
            await _repository.DidNotReceive().ConsultarAsync(Arg.Any<int>(), Arg.Any<FiltroManutencao>());
        }

        [Fact]
        public async Task Delete_QuandoExiste_DeveRemoverERetornarTrue()
        {
            var existente = NovaManutencao(4);
            _repository.GetByIdAsync(4, 1).Returns(existente);

            var handler = new DeleteManutencaoHandler(_repository, _currentUser, _auditoria, NullLogger<DeleteManutencaoHandler>.Instance);

            var resultado = await handler.HandleAsync(new DeleteManutencaoCommand(4));

            Assert.True(resultado);
            await _repository.Received(1).DeleteAsync(existente);
        }

        [Fact]
        public async Task Delete_QuandoNaoExiste_DeveRetornarFalse()
        {
            _repository.GetByIdAsync(123, 1).Returns((Manutencao?)null);

            var handler = new DeleteManutencaoHandler(_repository, _currentUser, _auditoria, NullLogger<DeleteManutencaoHandler>.Instance);

            var resultado = await handler.HandleAsync(new DeleteManutencaoCommand(123));

            Assert.False(resultado);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<Manutencao>());
        }

        [Fact]
        public async Task Concluir_DeveRegistrarAuditoriaComATransicaoDeStatus()
        {
            var pendente = NovaManutencao(9);
            _repository.GetByIdAsync(9, 1).Returns(pendente);
            _repository.UpdateAsync(Arg.Any<Manutencao>()).Returns(ci => ci.Arg<Manutencao>());
            _veiculoRepository.GetByIdAsync(pendente.VeiculoId, 1).Returns(NovoVeiculo(pendente.VeiculoId));

            var handler = new ConcluirManutencaoHandler(_repository, _veiculoRepository, _currentUser, _auditoria,
                NullLogger<ConcluirManutencaoHandler>.Instance);

            await handler.HandleAsync(new ConcluirManutencaoCommand(9, new ConcluirManutencaoRequest
            {
                QuilometragemRealizada = 61_240,
                DataRealizacao = new DateTime(2026, 8, 28)
            }));

            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.Manutencao,
                AcoesAuditoria.Concluiu,
                9,
                Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>>(a =>
                    a.Any(c => c.Campo == "Status" && c.Para == nameof(StatusManutencao.Realizada))));
        }

        [Fact]
        public async Task Delete_QuandoNaoExiste_NaoDeveRegistrarAuditoria()
        {
            _repository.GetByIdAsync(123, 1).Returns((Manutencao?)null);

            var handler = new DeleteManutencaoHandler(_repository, _currentUser, _auditoria, NullLogger<DeleteManutencaoHandler>.Instance);

            await handler.HandleAsync(new DeleteManutencaoCommand(123));

            // Nada aconteceu de fato: um "não encontrado" não é evento de trilha.
            await _auditoria.DidNotReceive().RegistrarAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<IEnumerable<AlteracaoCampo>>());
        }

        private GetResumoManutencoesHandler ResumoHandler() =>
            new(_repository, _currentUser, NullLogger<GetResumoManutencoesHandler>.Instance);

        [Fact]
        public async Task Resumo_DeveContarAtrasadasEVencendoEscopadoNaEmpresa()
        {
            _repository.ListarPendentesAsync(1).Returns(
            [
                NovaManutencao(id: 1, quilometragemPrevista: 60_000, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 2, quilometragemPrevista: 50_400, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 3, quilometragemPrevista: 50_500, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 4, quilometragemPrevista: 49_000, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 5, quilometragemPrevista: 50_501, quilometragemVeiculo: 50_000)
            ]);

            var resumo = await ResumoHandler().HandleAsync(new GetResumoManutencoesQuery());

            Assert.Equal(1, resumo.Atrasadas);
            Assert.Equal(2, resumo.Vencendo);
            await _repository.Received(1).ListarPendentesAsync(1);
        }

        [Fact]
        public async Task Resumo_DeveListarAtrasadasAntesEDentroDeCadaGrupoOMaisUrgente()
        {
            _repository.ListarPendentesAsync(1).Returns(
            [
                NovaManutencao(id: 1, quilometragemPrevista: 50_300, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 2, quilometragemPrevista: 49_800, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 3, quilometragemPrevista: 50_100, quilometragemVeiculo: 50_000),
                NovaManutencao(id: 4, quilometragemPrevista: 47_000, quilometragemVeiculo: 50_000)
            ]);

            var resumo = await ResumoHandler().HandleAsync(new GetResumoManutencoesQuery());

            Assert.Equal([4, 2, 3, 1], resumo.Urgentes.Select(m => m.Id));
        }

        [Fact]
        public async Task Resumo_DeveVencerPelaDataPrevistaMesmoComKmSobrando()
        {
            var vencidaPorData = NovaManutencao(id: 1, quilometragemPrevista: 90_000, quilometragemVeiculo: 50_000);
            vencidaPorData.DataPrevista = DateTime.Now.Date.AddDays(-1);
            _repository.ListarPendentesAsync(1).Returns([vencidaPorData]);

            var resumo = await ResumoHandler().HandleAsync(new GetResumoManutencoesQuery());

            Assert.Equal(1, resumo.Atrasadas);
            Assert.Equal(0, resumo.Vencendo);
        }

        [Fact]
        public async Task Resumo_DeveCompararPrazoEKmNaMesmaEscala()
        {
            Manutencao ComPrazo(int id, int kmRestantes, int dias)
            {
                var manutencao = NovaManutencao(id: id, quilometragemPrevista: 50_000 + kmRestantes, quilometragemVeiculo: 50_000);
                manutencao.DataPrevista = DateTime.Now.Date.AddDays(dias);
                return manutencao;
            }

            _repository.ListarPendentesAsync(1).Returns(
            [
                NovaManutencao(id: 1, quilometragemPrevista: 50_250, quilometragemVeiculo: 50_000),
                ComPrazo(id: 2, kmRestantes: 8_000, dias: 14),
                ComPrazo(id: 3, kmRestantes: 8_000, dias: 1),
                ComPrazo(id: 4, kmRestantes: 8_000, dias: 0)
            ]);

            var resumo = await ResumoHandler().HandleAsync(new GetResumoManutencoesQuery());

            Assert.Equal(1, resumo.Atrasadas);
            Assert.Equal(3, resumo.Vencendo);
            Assert.Equal([4, 3, 1, 2], resumo.Urgentes.Select(m => m.Id));
        }

        [Fact]
        public async Task Resumo_DeveLimitarUrgentesSemLimitarAsContagens()
        {
            var atrasadas = Enumerable.Range(1, RegrasDeManutencao.LimiteUrgentes + 3)
                .Select(id => NovaManutencao(id: id, quilometragemPrevista: 40_000, quilometragemVeiculo: 50_000))
                .ToList();
            _repository.ListarPendentesAsync(1).Returns(atrasadas);

            var resumo = await ResumoHandler().HandleAsync(new GetResumoManutencoesQuery());

            Assert.Equal(RegrasDeManutencao.LimiteUrgentes + 3, resumo.Atrasadas);
            Assert.Equal(RegrasDeManutencao.LimiteUrgentes, resumo.Urgentes.Count());
        }

        [Fact]
        public async Task GetManutencaoById_QuandoExiste_DeveDevolverOMapeamento()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovaManutencao(7));

            var resultado = await new GetManutencaoByIdHandler(_repository, _currentUser, NullLogger<GetManutencaoByIdHandler>.Instance).HandleAsync(new GetManutencaoByIdQuery(7));

            Assert.NotNull(resultado);
            Assert.Equal(7, resultado.Id);
        }

        [Fact]
        public async Task GetManutencaoById_QuandoNaoExisteNaEmpresa_DeveDevolverNull()
        {
            _repository.GetByIdAsync(7, 1).Returns((Manutencao?)null);

            var resultado = await new GetManutencaoByIdHandler(_repository, _currentUser, NullLogger<GetManutencaoByIdHandler>.Instance).HandleAsync(new GetManutencaoByIdQuery(7));

            Assert.Null(resultado);
        }
    }
}

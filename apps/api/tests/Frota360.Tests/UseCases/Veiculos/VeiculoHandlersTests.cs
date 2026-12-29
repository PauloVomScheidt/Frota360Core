using Frota360.Application.Common;
using Frota360.Application.DTOs.Veiculo.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos.Commands.CreateVeiculo;
using Frota360.Application.UseCases.Veiculos.Commands.DeleteVeiculo;
using Frota360.Application.UseCases.Veiculos.Commands.UpdateVeiculo;
using Frota360.Application.UseCases.Veiculos.Queries.GetAllVeiculos;
using Frota360.Application.UseCases.Veiculos.Queries.GetVeiculoById;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.Veiculos
{
    public class VeiculoHandlersTests
    {
        private static readonly int[] SoOVeiculo2EmRota = [2];

        private readonly IVeiculoRepository _repository = Substitute.For<IVeiculoRepository>();
        private readonly ICategoriaVeiculoRepository _categoriaRepository = Substitute.For<ICategoriaVeiculoRepository>();
        private readonly IRotaRepository _rotaRepository = Substitute.For<IRotaRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();
        private readonly IAbastecimentoRepository _abastecimentoRepository = Substitute.For<IAbastecimentoRepository>();
        private readonly IDespesaRepository _despesaRepository = Substitute.For<IDespesaRepository>();
        private readonly IManutencaoRepository _manutencaoRepository = Substitute.For<IManutencaoRepository>();
        private readonly IDocumentoRepository _documentoRepository = Substitute.For<IDocumentoRepository>();

        private DeleteVeiculoHandler CriarDeleteHandler() =>
            new(_repository, _rotaRepository, _abastecimentoRepository, _despesaRepository, _manutencaoRepository,
                _documentoRepository, _currentUser, _auditoria, NullLogger<DeleteVeiculoHandler>.Instance);

        public VeiculoHandlersTests()
        {
            _currentUser.EmpresaId.Returns(1);
        }

        private static Veiculo NovoVeiculo(int id = 1) => new()
        {
            Id = id,
            NomeVeiculo = "Strada",
            MarcaVeiculo = "Fiat",
            Placa = "ABC1D23",
            Quilometragem = 50_000,
            DataInclusao = new DateTime(2024, 1, 1)
        };

        [Fact]
        public async Task Create_DevePersistirEMapearResposta()
        {
            _repository.AddAsync(Arg.Any<Veiculo>())
                .Returns(ci =>
                {
                    var v = ci.Arg<Veiculo>();
                    v.Id = 3;
                    return v;
                });

            var handler = new CreateVeiculoHandler(_repository, _categoriaRepository, _currentUser, _auditoria, NullLogger<CreateVeiculoHandler>.Instance);
            var request = new CreateVeiculoRequest
            {
                NomeVeiculo = "Saveiro",
                MarcaVeiculo = "VW",
                Placa = "XYZ9K88",
                Quilometragem = 1200
            };

            var resposta = await handler.HandleAsync(new CreateVeiculoCommand(request));

            Assert.Equal(3, resposta.Id);
            Assert.Equal("Saveiro", resposta.NomeVeiculo);
            Assert.Equal("XYZ9K88", resposta.Placa);
            await _repository.Received(1).AddAsync(Arg.Is<Veiculo>(v => v.EmpresaId == 1 && v.DataInclusao != default));
        }

        [Fact]
        public async Task Update_QuandoExiste_DeveAtualizarERetornarResposta()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _repository.UpdateAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());

            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);
            var request = new UpdateVeiculoRequest
            {
                NomeVeiculo = "Strada Volcano",
                MarcaVeiculo = "Fiat",
                Placa = "ABC1D23",
                Quilometragem = 60_000
            };

            var resposta = await handler.HandleAsync(new UpdateVeiculoCommand(7, request));

            Assert.NotNull(resposta);
            Assert.Equal("Strada Volcano", resposta!.NomeVeiculo);
            Assert.Equal(60_000, resposta.Quilometragem);
            await _repository.Received(1).UpdateAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Update_QuandoNaoExiste_DeveRetornarNull()
        {
            _repository.GetByIdAsync(99, 1).Returns((Veiculo?)null);

            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            var resposta = await handler.HandleAsync(
                new UpdateVeiculoCommand(99, new UpdateVeiculoRequest()));

            Assert.Null(resposta);
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }

        /// <summary>RN09 — a placa é persistida sempre em maiúsculas, venha como vier.</summary>
        [Fact]
        public async Task Create_DeveNormalizarAPlacaParaMaiusculas()
        {
            _repository.AddAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());

            var handler = new CreateVeiculoHandler(_repository, _categoriaRepository, _currentUser, _auditoria, NullLogger<CreateVeiculoHandler>.Instance);

            var resposta = await handler.HandleAsync(new CreateVeiculoCommand(new CreateVeiculoRequest
            {
                NomeVeiculo = "Saveiro",
                MarcaVeiculo = "VW",
                Placa = " abc1d23 ",
                Quilometragem = 0
            }));

            Assert.Equal("ABC1D23", resposta.Placa);
        }

        /// <summary>RN02 — placa repetida na empresa é recusada antes de gravar.</summary>
        [Fact]
        public async Task Create_ComPlacaJaCadastradaNaEmpresa_DeveLancarSemPersistir()
        {
            _repository.ExistePlacaAsync(1, "ABC1D23").Returns(true);

            var handler = new CreateVeiculoHandler(_repository, _categoriaRepository, _currentUser, _auditoria, NullLogger<CreateVeiculoHandler>.Instance);

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                handler.HandleAsync(new CreateVeiculoCommand(new CreateVeiculoRequest
                {
                    NomeVeiculo = "Saveiro",
                    MarcaVeiculo = "VW",
                    Placa = " abc1d23 ",
                    Quilometragem = 0
                })));

            Assert.Contains("ABC1D23", erro.Message);
            await _repository.DidNotReceive().AddAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Update_ComPlacaDeOutroVeiculoDaEmpresa_DeveLancarSemPersistir()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _repository.ExistePlacaAsync(1, "XYZ9K88", 7).Returns(true);

            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                handler.HandleAsync(new UpdateVeiculoCommand(7, new UpdateVeiculoRequest
                {
                    NomeVeiculo = "Strada",
                    MarcaVeiculo = "Fiat",
                    Placa = "xyz9k88",
                    Quilometragem = 50_000
                })));

            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Update_MantendoAPropriaPlaca_DeveConsultarIgnorandoOProprioVeiculo()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _repository.UpdateAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());

            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            var resposta = await handler.HandleAsync(new UpdateVeiculoCommand(7, new UpdateVeiculoRequest
            {
                NomeVeiculo = "Strada",
                MarcaVeiculo = "Fiat",
                Placa = "ABC1D23",
                Quilometragem = 50_000
            }));

            Assert.NotNull(resposta);
            await _repository.Received(1).ExistePlacaAsync(1, "ABC1D23", 7);
        }

        [Fact]
        public async Task Delete_QuandoExiste_DeveRemoverERetornarTrue()
        {
            var existente = NovoVeiculo(4);
            _repository.GetByIdAsync(4, 1).Returns(existente);
            _rotaRepository.ExisteComVeiculoAsync(1, 4).Returns(false);

            var handler = CriarDeleteHandler();

            var resultado = await handler.HandleAsync(new DeleteVeiculoCommand(4));

            Assert.True(resultado);
            await _repository.Received(1).DeleteAsync(existente);
        }

        /// <summary>
        /// RN08 — o veículo com rota associada não pode sumir: a rota guarda o histórico de
        /// quilometragem e ficaria apontando para um registro inexistente.
        /// </summary>
        [Fact]
        public async Task Delete_ComRotasAssociadas_DeveLancarENaoRemover()
        {
            _repository.GetByIdAsync(4, 1).Returns(NovoVeiculo(4));
            _rotaRepository.ExisteComVeiculoAsync(1, 4).Returns(true);

            var handler = CriarDeleteHandler();

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                handler.HandleAsync(new DeleteVeiculoCommand(4)));

            Assert.Equal(
                "Não é possível excluir um veículo com rotas associadas. Inative-o para tirá-lo das listas sem perder o histórico.",
                erro.Message);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<Veiculo>());
        }

        /// <summary>A FK da manutenção é Restrict: sem a guarda, o banco recusaria e o usuário veria um 500.</summary>
        [Fact]
        public async Task Delete_ComManutencoes_DeveSugerirInativarENaoRemover()
        {
            _repository.GetByIdAsync(4, 1).Returns(NovoVeiculo(4));
            _manutencaoRepository.ExisteComVeiculoAsync(1, 4).Returns(true);

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarDeleteHandler().HandleAsync(new DeleteVeiculoCommand(4)));

            Assert.Contains("Inative-o", erro.Message);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Delete_ComDocumentoCadastrado_DeveRecusar()
        {
            _repository.GetByIdAsync(4, 1).Returns(NovoVeiculo(4));
            _documentoRepository.ExisteComVeiculoAsync(1, 4).Returns(true);

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarDeleteHandler().HandleAsync(new DeleteVeiculoCommand(4)));

            Assert.Contains("documentos cadastrados", erro.Message);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<Veiculo>());
        }

        private static UpdateVeiculoRequest MudarSituacao(bool ativo) => new()
        {
            NomeVeiculo = "Strada",
            MarcaVeiculo = "Fiat",
            Placa = "ABC1D23",
            Quilometragem = 50_000,
            Ativo = ativo
        };

        [Fact]
        public async Task Update_Inativando_DeveGravarEAuditarSoASituacao()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _repository.UpdateAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());
            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            var resposta = await handler.HandleAsync(new UpdateVeiculoCommand(7, MudarSituacao(ativo: false)));

            Assert.False(resposta!.Ativo);
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Veiculo, AcoesAuditoria.Atualizou, 7, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>?>(a => a!.Single().Campo == "Ativo"));
        }

        [Fact]
        public async Task Update_InativandoVeiculoEmRota_DeveRecusar()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _rotaRepository.ExisteRotaAtivaComVeiculoAsync(1, 7).Returns(true);
            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                handler.HandleAsync(new UpdateVeiculoCommand(7, MudarSituacao(ativo: false))));

            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task Update_Reativando_DeveGravar()
        {
            var inativo = NovoVeiculo(7);
            inativo.Ativo = false;
            _repository.GetByIdAsync(7, 1).Returns(inativo);
            _repository.UpdateAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());
            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            Assert.True((await handler.HandleAsync(new UpdateVeiculoCommand(7, MudarSituacao(ativo: true))))!.Ativo);
        }

        [Fact]
        public async Task Delete_QuandoNaoExiste_DeveRetornarFalse()
        {
            _repository.GetByIdAsync(123, 1).Returns((Veiculo?)null);

            var handler = CriarDeleteHandler();

            var resultado = await handler.HandleAsync(new DeleteVeiculoCommand(123));

            Assert.False(resultado);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<Veiculo>());
        }

        [Fact]
        public async Task GetAll_DeveMapearTodosOsVeiculos()
        {
            _repository.GetAllAsync(1).Returns(new[] { NovoVeiculo(1), NovoVeiculo(2) });
            _rotaRepository.GetVeiculosEmRotaAsync(1).Returns([]);

            var handler = new GetAllVeiculosHandler(_repository, _rotaRepository, _currentUser, NullLogger<GetAllVeiculosHandler>.Instance);

            var resposta = (await handler.HandleAsync(new GetAllVeiculosQuery())).ToList();

            Assert.Equal(2, resposta.Count);
        }

        /// <summary>
        /// `EmRota` é derivado na leitura, como `Atrasada` na manutenção — e a consulta é
        /// uma só para a lista inteira, não uma por veículo.
        /// </summary>
        [Fact]
        public async Task GetAll_DeveMarcarComoEmRotaSoOsVeiculosComRotaAberta()
        {
            _repository.GetAllAsync(1).Returns(new[] { NovoVeiculo(1), NovoVeiculo(2), NovoVeiculo(3) });
            _rotaRepository.GetVeiculosEmRotaAsync(1).Returns(SoOVeiculo2EmRota);

            var handler = new GetAllVeiculosHandler(_repository, _rotaRepository, _currentUser, NullLogger<GetAllVeiculosHandler>.Instance);

            var resposta = (await handler.HandleAsync(new GetAllVeiculosQuery())).ToList();

            Assert.False(resposta.Single(v => v.Id == 1).EmRota);
            Assert.True(resposta.Single(v => v.Id == 2).EmRota);
            Assert.False(resposta.Single(v => v.Id == 3).EmRota);

            // Escopado na empresa do token, e uma única consulta para os três veículos.
            await _rotaRepository.Received(1).GetVeiculosEmRotaAsync(1);
        }

        [Fact]
        public async Task GetById_DeveConsultarARotaAbertaDaquelVeiculoEscopadaNaEmpresa()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _rotaRepository.ExisteRotaAtivaComVeiculoAsync(1, 7).Returns(true);

            var handler = new GetVeiculoByIdHandler(_repository, _rotaRepository, _categoriaRepository, _currentUser,
                NullLogger<GetVeiculoByIdHandler>.Instance);

            var resposta = await handler.HandleAsync(new GetVeiculoByIdQuery(7));

            Assert.True(resposta!.EmRota);
            await _rotaRepository.Received(1).ExisteRotaAtivaComVeiculoAsync(1, 7);
        }

        /// <summary>Editar a ficha não tira o carro da estrada.</summary>
        [Fact]
        public async Task Update_DevePreservarEmRotaNaResposta()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _repository.UpdateAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());
            _rotaRepository.ExisteRotaAtivaComVeiculoAsync(1, 7).Returns(true);

            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            var resposta = await handler.HandleAsync(new UpdateVeiculoCommand(7, new UpdateVeiculoRequest
            {
                NomeVeiculo = "Strada Volcano",
                MarcaVeiculo = "Fiat",
                Placa = "ABC1D23",
                Quilometragem = 60_000
            }));

            Assert.True(resposta!.EmRota);
        }

        [Fact]
        public async Task Update_DeveRegistrarAuditoriaComODiffDosCamposAlterados()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovoVeiculo(7));
            _repository.UpdateAsync(Arg.Any<Veiculo>()).Returns(ci => ci.Arg<Veiculo>());

            var handler = new UpdateVeiculoHandler(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria, NullLogger<UpdateVeiculoHandler>.Instance);

            await handler.HandleAsync(new UpdateVeiculoCommand(7, new UpdateVeiculoRequest
            {
                NomeVeiculo = "Strada",
                MarcaVeiculo = "Fiat",
                Placa = "XYZ9K87",     // era ABC1D23
                Quilometragem = 50_000 // igual: não deve entrar no diff
            }));

            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.Veiculo,
                AcoesAuditoria.Atualizou,
                7,
                Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>>(a =>
                    a.Count() == 1 && a.Single().Campo == "Placa" && a.Single().Para == "XYZ9K87"));
        }

        [Fact]
        public async Task GetVeiculoById_QuandoNaoExisteNaEmpresa_DeveDevolverNull()
        {
            _repository.GetByIdAsync(7, 1).Returns((Veiculo?)null);

            var resultado = await new GetVeiculoByIdHandler(_repository, _rotaRepository, _categoriaRepository, _currentUser, NullLogger<GetVeiculoByIdHandler>.Instance).HandleAsync(new GetVeiculoByIdQuery(7));

            Assert.Null(resultado);
        }

        private UpdateVeiculoHandler CriarUpdateHandler() => new(_repository, _categoriaRepository, _rotaRepository, _currentUser, _auditoria,
            NullLogger<UpdateVeiculoHandler>.Instance);

        private static UpdateVeiculoRequest ComCategoria(int? id) => new()
        {
            NomeVeiculo = "Strada", MarcaVeiculo = "Fiat", Placa = "ABC1D23", Quilometragem = 50_000, CategoriaVeiculoId = id
        };

        [Fact]
        public async Task Create_ComCategoria_DeveGravarEDevolverONome()
        {
            _categoriaRepository.GetByIdAsync(3, 1).Returns(new CategoriaVeiculo { Id = 3, Nome = "Carro" });
            _repository.AddAsync(Arg.Any<Veiculo>()).Returns(c => c.Arg<Veiculo>());
            var handler = new CreateVeiculoHandler(_repository, _categoriaRepository, _currentUser, _auditoria, NullLogger<CreateVeiculoHandler>.Instance);

            var resposta = await handler.HandleAsync(new CreateVeiculoCommand(new CreateVeiculoRequest { Placa = "ABC1D23", CategoriaVeiculoId = 3 }));

            Assert.Equal((3, "Carro"), (resposta.CategoriaVeiculoId, resposta.CategoriaNome));
        }

        [Fact]
        public async Task Update_TrocandoACategoria_DeveAuditarPelosNomes()
        {
            var veiculo = NovoVeiculo();
            veiculo.CategoriaVeiculoId = 3;
            _repository.GetByIdAsync(1, 1).Returns(veiculo);
            _repository.UpdateAsync(veiculo).Returns(veiculo);
            _categoriaRepository.GetByIdAsync(3, 1).Returns(new CategoriaVeiculo { Id = 3, Nome = "Carro" });
            _categoriaRepository.GetByIdAsync(4, 1).Returns(new CategoriaVeiculo { Id = 4, Nome = "Moto" });

            var resposta = await CriarUpdateHandler().HandleAsync(new UpdateVeiculoCommand(1, ComCategoria(4)));

            Assert.Equal((4, "Moto"), (resposta!.CategoriaVeiculoId, resposta.CategoriaNome));
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Veiculo, AcoesAuditoria.Atualizou, 1, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>?>(a => a!.Single().Campo == "Categoria" && a!.Single().De == "Carro" && a!.Single().Para == "Moto"));
        }

        [Fact]
        public async Task Update_CategoriaInativa_SoContinuaEmQuemJaATinha()
        {
            var veiculo = NovoVeiculo();
            _repository.GetByIdAsync(1, 1).Returns(veiculo);
            _repository.UpdateAsync(veiculo).Returns(veiculo);
            _categoriaRepository.GetByIdAsync(3, 1).Returns(new CategoriaVeiculo { Id = 3, Nome = "Carro", Ativo = false });

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarUpdateHandler().HandleAsync(new UpdateVeiculoCommand(1, ComCategoria(3))));
            Assert.Contains("está inativa", erro.Message);

            veiculo.CategoriaVeiculoId = 3;
            Assert.Equal("Carro", (await CriarUpdateHandler().HandleAsync(new UpdateVeiculoCommand(1, ComCategoria(3))))!.CategoriaNome);
        }

        [Fact]
        public async Task Update_CategoriaDeOutraEmpresa_DeveRecusar()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovoVeiculo());

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarUpdateHandler().HandleAsync(new UpdateVeiculoCommand(1, ComCategoria(99))));
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Veiculo>());
        }
    }
}

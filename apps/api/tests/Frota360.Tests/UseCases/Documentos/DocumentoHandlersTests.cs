using Frota360.Application.Common;
using Frota360.Application.DTOs.Documento.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Documentos.Commands.CreateDocumento;
using Frota360.Application.UseCases.Documentos.Commands.DeleteDocumento;
using Frota360.Application.UseCases.Documentos.Commands.UpdateDocumento;
using Frota360.Application.UseCases.Documentos.Queries.GetAllDocumentos;
using Frota360.Application.UseCases.Documentos.Queries.GetDocumentoById;
using Frota360.Application.UseCases.Documentos.Queries.GetResumoDocumentos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Frota360.Tests.UseCases.Documentos
{
    public class DocumentoHandlersTests
    {
        private readonly IDocumentoRepository _repository = Substitute.For<IDocumentoRepository>();
        private readonly IVeiculoRepository _veiculos = Substitute.For<IVeiculoRepository>();
        private readonly IUsuarioRepository _usuarios = Substitute.For<IUsuarioRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        public DocumentoHandlersTests()
        {
            _currentUser.EmpresaId.Returns(1);
            _veiculos.GetByIdAsync(5, 1).Returns(new Veiculo { Id = 5, Placa = "ABC1D23", NomeVeiculo = "Strada" });
            _usuarios.GetMotoristaByIdAsync(41, 1).Returns(new Usuario { Id = 41, Nome = "Ana", Role = Roles.Motorista });
            _repository.AddAsync(Arg.Any<Documento>()).Returns(ci => ci.Arg<Documento>());
            _repository.UpdateAsync(Arg.Any<Documento>()).Returns(ci => ci.Arg<Documento>());
        }

        private CreateDocumentoHandler Create() =>
            new(_repository, _veiculos, _usuarios, _currentUser, _auditoria, NullLogger<CreateDocumentoHandler>.Instance);

        private UpdateDocumentoHandler Update() =>
            new(_repository, _currentUser, _auditoria, NullLogger<UpdateDocumentoHandler>.Instance);

        private DeleteDocumentoHandler Delete() =>
            new(_repository, _currentUser, _auditoria, NullLogger<DeleteDocumentoHandler>.Instance);

        private static CreateDocumentoRequest DoVeiculo(string tipo = "Licenciamento", string? descricao = null) => new()
        {
            Tipo = tipo, VeiculoId = 5, Descricao = descricao, DataVencimento = new DateTime(2027, 3, 31, 15, 0, 0)
        };

        private static CreateDocumentoRequest Cnh(string? descricao = null) => new()
        {
            Tipo = "Cnh", MotoristaId = 41, Descricao = descricao, DataVencimento = new DateTime(2027, 3, 31)
        };

        private static Documento Existente(TipoDocumento tipo = TipoDocumento.Licenciamento) => new()
        {
            Id = 9, EmpresaId = 1, Tipo = tipo, DataVencimento = new DateTime(2026, 3, 31), Veiculo = new Veiculo { Placa = "ABC1D23", Ativo = true }
        };

        [Fact]
        public async Task Create_DevePersistirNaEmpresaSoComODia_EAuditar()
        {
            var resposta = await Create().HandleAsync(new CreateDocumentoCommand(DoVeiculo()));

            Assert.Equal("ABC1D23", resposta.VeiculoPlaca);
            await _repository.Received(1).AddAsync(Arg.Is<Documento>(d =>
                d.EmpresaId == 1 && d.VeiculoId == 5 && d.MotoristaId == null && d.DataVencimento == new DateTime(2027, 3, 31)));
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Documento, AcoesAuditoria.Criou, Arg.Any<int?>(),
                "Cadastrou o documento licenciamento do veículo ABC1D23, com vencimento em 31/03/2027", Arg.Any<IReadOnlyList<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Create_ComDonoDeOutraEmpresa_DeveRecusar()
        {
            _currentUser.EmpresaId.Returns(2);

            await Assert.ThrowsAsync<InvalidOperationException>(() => Create().HandleAsync(new CreateDocumentoCommand(DoVeiculo())));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Create().HandleAsync(new CreateDocumentoCommand(Cnh())));
            await _repository.DidNotReceive().AddAsync(Arg.Any<Documento>());
        }

        [Fact]
        public async Task Create_CnhOuLicenciamentoRepetido_DeveMandarRenovar()
        {
            _repository.ExisteDoTipoAsync(1, TipoDocumento.Licenciamento, 5, null).Returns(true);
            _repository.ExisteDoTipoAsync(1, TipoDocumento.Cnh, null, 41).Returns(true);

            var veiculo = await Assert.ThrowsAsync<InvalidOperationException>(() => Create().HandleAsync(new CreateDocumentoCommand(DoVeiculo())));
            var cnh = await Assert.ThrowsAsync<InvalidOperationException>(() => Create().HandleAsync(new CreateDocumentoCommand(Cnh())));

            Assert.Contains("troque a data", veiculo.Message);
            Assert.Contains("CNH", cnh.Message);
        }

        [Fact]
        public async Task Create_SeguroPodeSeRepetir()
        {
            _repository.ExisteDoTipoAsync(1, TipoDocumento.Seguro, 5, null).Returns(true);

            Assert.Equal("Carga", (await Create().HandleAsync(new CreateDocumentoCommand(DoVeiculo("Seguro", " Carga ")))).Descricao);
        }

        [Fact]
        public async Task Create_OutroExigeDescricao_ECnhNaoAAceita()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Create().HandleAsync(new CreateDocumentoCommand(DoVeiculo("Outro", " "))));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Create().HandleAsync(new CreateDocumentoCommand(Cnh("12345678900"))));
        }

        [Fact]
        public async Task Update_DeveTrocarADataEGuardarAAnteriorNaTrilha()
        {
            _repository.GetByIdAsync(9, 1).Returns(Existente());

            var resposta = await Update().HandleAsync(new UpdateDocumentoCommand(9, new() { DataVencimento = new DateTime(2027, 3, 31) }));

            Assert.Equal(new DateTime(2027, 3, 31), resposta!.DataVencimento);
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Documento, AcoesAuditoria.Atualizou, 9, Arg.Any<string>(),
                Arg.Is<IReadOnlyList<AlteracaoCampo>?>(a => a!.Single().Campo == "Vencimento" && a!.Single().De!.Contains("2026")));
        }

        [Fact]
        public async Task Update_OutroSemDescricao_DeveRecusar()
        {
            _repository.GetByIdAsync(9, 1).Returns(Existente(TipoDocumento.Outro));

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Update().HandleAsync(new UpdateDocumentoCommand(9, new() { DataVencimento = DateTime.Now })));
        }

        [Fact]
        public async Task Delete_DeveRemoverEAuditar()
        {
            var documento = Existente();
            _repository.GetByIdAsync(9, 1).Returns(documento);

            Assert.True(await Delete().HandleAsync(new DeleteDocumentoCommand(9)));

            await _repository.Received(1).DeleteAsync(documento);
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Documento, AcoesAuditoria.Excluiu, 9,
                Arg.Any<string>(), Arg.Any<IReadOnlyList<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Inexistente_DeveDevolverNuloOuFalso_SemAuditar()
        {
            Assert.Null(await Update().HandleAsync(new UpdateDocumentoCommand(8, new())));
            Assert.False(await Delete().HandleAsync(new DeleteDocumentoCommand(8)));
            Assert.Empty(_auditoria.ReceivedCalls());
        }

        [Fact]
        public async Task Consultas_DevemUsarAEmpresaDoToken()
        {
            _repository.ListarAsync(1).Returns([Existente()]);
            _repository.GetByIdAsync(9, 1).Returns(Existente());

            Assert.Single(await new GetAllDocumentosHandler(_repository, _currentUser, NullLogger<GetAllDocumentosHandler>.Instance).HandleAsync(new()));
            Assert.Equal(1, (await new GetResumoDocumentosHandler(_repository, _currentUser, NullLogger<GetResumoDocumentosHandler>.Instance).HandleAsync(new())).Vencidos);
            Assert.Equal(9, (await new GetDocumentoByIdHandler(_repository, _currentUser, NullLogger<GetDocumentoByIdHandler>.Instance).HandleAsync(new(9)))!.Id);
        }

        [Fact]
        public async Task ErroDoBanco_DevePropagar()
        {
            _repository.ListarAsync(1).ThrowsAsync(new TimeoutException());
            _repository.GetByIdAsync(9, 1).ThrowsAsync(new TimeoutException());
            _repository.AddAsync(Arg.Any<Documento>()).ThrowsAsync(new TimeoutException());

            await Assert.ThrowsAsync<TimeoutException>(() => new GetAllDocumentosHandler(_repository, _currentUser, NullLogger<GetAllDocumentosHandler>.Instance).HandleAsync(new()));
            await Assert.ThrowsAsync<TimeoutException>(() => Create().HandleAsync(new CreateDocumentoCommand(DoVeiculo())));
            await Assert.ThrowsAsync<TimeoutException>(() => Update().HandleAsync(new UpdateDocumentoCommand(9, new())));
            await Assert.ThrowsAsync<TimeoutException>(() => Delete().HandleAsync(new DeleteDocumentoCommand(9)));
        }
    }
}

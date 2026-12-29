using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Veiculos.Queries.GetDossieDoVeiculo
{
    public sealed class GetDossieDoVeiculoHandler(IVeiculoRepository veiculoRepository,
                                                  ICategoriaVeiculoRepository categoriaRepository,
                                                  IManutencaoRepository manutencaoRepository,
                                                  IDocumentoRepository documentoRepository,
                                                  ICurrentUserService currentUser)
        : IQueryHandler<GetDossieDoVeiculoQuery, DossieDoVeiculoResponse?>
    {
        public async Task<DossieDoVeiculoResponse?> HandleAsync(GetDossieDoVeiculoQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var veiculo = await veiculoRepository.GetByIdAsync(query.Id, empresaId);
            if (veiculo is null)
                return null;

            var categoria = veiculo.CategoriaVeiculoId is int categoriaId
                ? await categoriaRepository.GetByIdAsync(categoriaId, empresaId)
                : null;
            var odometro = await veiculoRepository.ListarOdometroPorMesAsync(empresaId, veiculo.Id);
            var manutencoes = await manutencaoRepository.ListarDosVeiculosAsync(empresaId, [veiculo.Id]);
            var documentos = await documentoRepository.ListarAsync(empresaId);
            var hoje = DateTime.Now.Date;

            return new DossieDoVeiculoResponse
            {
                Nome = veiculo.NomeVeiculo,
                Marca = veiculo.MarcaVeiculo,
                Placa = veiculo.Placa,
                Ano = veiculo.Ano,
                Categoria = categoria?.Nome,
                Quilometragem = veiculo.Quilometragem,
                PrimeiroRegistro = odometro.Count > 0 ? odometro.Min(o => o.Primeira) : null,
                UltimoRegistro = odometro.Count > 0 ? odometro.Max(o => o.Ultima) : null,
                Odometro = [.. odometro.Select(o => new OdometroDoMesResponse(o.Ano, o.Mes, o.Quilometragem))],
                Manutencoes = [.. manutencoes
                    .Where(m => m.Status == StatusManutencao.Realizada)
                    .OrderByDescending(m => m.DataRealizacao).ThenByDescending(m => m.Id)
                    .Select(m => new ManutencaoDoDossieResponse
                    {
                        Tipo = m.Tipo?.Nome ?? string.Empty,
                        Data = m.DataRealizacao,
                        Quilometragem = m.QuilometragemRealizada,
                        Custo = query.Interno ? m.Custo : null,
                        Observacao = query.Interno ? m.Observacao : null
                    })],
                Atrasadas = [.. manutencoes
                    .Select(m => m.ToResponse())
                    .Where(m => m.Atrasada)
                    .OrdenarPorUrgencia()
                    .Select(m => new AtrasadaDoDossieResponse(m.TipoManutencaoNome, m.QuilometragemPrevista, m.DataPrevista, m.DescreverPrazo()))],
                Documentos = [.. documentos
                    .Where(d => d.VeiculoId == veiculo.Id)
                    .Select(d => new DocumentoDoDossieResponse(d.Tipo.ToString(), d.Descricao, d.DataVencimento, d.DataVencimento.Date < hoje))]
            };
        }
    }
}

using FluentValidation;
using Frota360.Application.DTOs.Convite.Request;
using Frota360.Application.DTOs.Veiculo.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;

namespace Frota360.Application.UseCases.Importacoes
{
    /// <summary>
    /// Lê e confere a planilha inteira sem gravar nada. A conferência e a importação passam por aqui:
    /// o que a tela mostrou não é aceito de volta, é refeito a partir do arquivo.
    /// </summary>
    public sealed class AnalisadorDaImportacao(ILeitorDePlanilha leitor,
                                               IVeiculoRepository veiculoRepository,
                                               IManutencaoRepository manutencaoRepository,
                                               ITipoManutencaoRepository tipoRepository,
                                               ICategoriaVeiculoRepository categoriaRepository,
                                               IUsuarioRepository usuarioRepository,
                                               IConviteRepository conviteRepository,
                                               IValidator<CreateVeiculoRequest> veiculoValidator,
                                               IValidator<CriarConviteRequest> conviteValidator,
                                               ICurrentUserService currentUser)
    {
        private const int QuilometragemMaxima = 2_000_000;
        private const int ObservacaoMaxima = 500;
        private const decimal CustoMaximo = 99_999_999.99m;
        private static readonly DateTime DataMinima = new(1990, 1, 1);

        private sealed record Frota(Dictionary<string, Veiculo> PorPlaca, Dictionary<string, TipoManutencao> Tipos, ILookup<int, Manutencao> Manutencoes);

        public async Task<AnaliseDaImportacao> AnalisarAsync(byte[] arquivo)
        {
            var planilha = leitor.Ler(arquivo, [.. LayoutDaPlanilha.Abas.Keys], LayoutDaPlanilha.LimiteDeLinhas);

            if (planilha.Abas.Count == 0)
                throw new PlanilhaInvalidaException("Nenhuma aba do modelo foi encontrada. Baixe o modelo e preencha as abas dele.");

            var abas = planilha.Abas.ToDictionary(a => a.Nome, a => LerCampos(a, planilha.DatasDesde1904));
            var analise = new AnaliseDaImportacao();
            var porPlaca = (await veiculoRepository.GetAllAsync(currentUser.EmpresaId)).ToDictionary(v => v.Placa);

            if (abas.TryGetValue(LayoutDaPlanilha.Veiculos, out var veiculos))
                AnalisarVeiculos(veiculos, porPlaca, await CarregarCategoriasAsync(), analise);

            var feitas = abas.GetValueOrDefault(LayoutDaPlanilha.ManutencoesFeitas);
            var aFazer = abas.GetValueOrDefault(LayoutDaPlanilha.ManutencoesAFazer);
            if (feitas is not null || aFazer is not null)
            {
                var frota = await CarregarFrotaAsync(porPlaca, [.. feitas ?? [], .. aFazer ?? []]);

                if (feitas is not null)
                    AnalisarManutencoes(LayoutDaPlanilha.ManutencoesFeitas, feitas, frota, analise, LerFeita, EhAMesmaFeita);
                if (aFazer is not null)
                    AnalisarManutencoes(LayoutDaPlanilha.ManutencoesAFazer, aFazer, frota, analise, LerAFazer, EhAMesmaAFazer);
            }

            if (abas.TryGetValue(LayoutDaPlanilha.Motoristas, out var motoristas))
                await AnalisarMotoristasAsync(motoristas, analise);

            return analise;
        }

        private static List<CamposDaLinha> LerCampos(AbaLida aba, bool datasDesde1904)
        {
            if (aba.Linhas.Count == 0)
                return [];

            var titulos = aba.Linhas[0].Celulas
                .GroupBy(c => CamposDaLinha.Chave(c.Value.Texto))
                .ToDictionary(g => g.Key, g => g.Min(c => c.Key));

            var colunas = new Dictionary<string, int>();
            foreach (var coluna in LayoutDaPlanilha.Abas[aba.Nome])
            {
                if (titulos.TryGetValue(CamposDaLinha.Chave(coluna.Titulo), out var posicao))
                    colunas[coluna.Titulo] = posicao;
                else if (coluna.Obrigatoria)
                    throw new PlanilhaInvalidaException(
                        $"A aba \"{aba.Nome}\" está sem a coluna \"{coluna.Titulo}\" na primeira linha. Baixe o modelo e confira os títulos.");
            }

            return [.. aba.Linhas.Skip(1).Select(linha => new CamposDaLinha(linha, colunas, datasDesde1904))];
        }

        private void AnalisarVeiculos(List<CamposDaLinha> linhas, Dictionary<string, Veiculo> porPlaca,
                                      Dictionary<string, CategoriaVeiculo> categorias, AnaliseDaImportacao analise)
        {
            var resultado = analise.Abas[LayoutDaPlanilha.Veiculos] = [];
            var linhaDaPlaca = new Dictionary<string, int>();

            foreach (var campos in linhas)
            {
                var placa = NormalizarPlaca(campos.Texto(LayoutDaPlanilha.Placa));

                if (placa.Length > 0 && !linhaDaPlaca.TryAdd(placa, campos.Numero))
                {
                    campos.Erros.Add($"Placa repetida: já está na linha {linhaDaPlaca[placa]}.");
                    resultado.Add(Concluir(campos, placa));
                    continue;
                }

                if (porPlaca.ContainsKey(placa))
                {
                    resultado.Add(Concluir(campos, placa, "Este veículo já está cadastrado."));
                    continue;
                }

                var request = new CreateVeiculoRequest
                {
                    Placa = placa,
                    NomeVeiculo = campos.Texto(LayoutDaPlanilha.Nome) ?? string.Empty,
                    MarcaVeiculo = campos.Texto(LayoutDaPlanilha.Marca) ?? string.Empty,
                    Ano = campos.Inteiro(LayoutDaPlanilha.Ano),
                    Quilometragem = campos.Inteiro(LayoutDaPlanilha.Quilometragem) ?? 0,
                    CapacidadeTanque = campos.Inteiro(LayoutDaPlanilha.CapacidadeDoTanque),
                    CategoriaVeiculoId = ResolverCategoria(campos, categorias)?.Id
                };
                campos.ExigirPreenchidos(LayoutDaPlanilha.Abas[LayoutDaPlanilha.Veiculos]);
                ExigirQuilometragem(campos, request.Quilometragem, minimo: 0);

                if (campos.Erros.Count == 0)
                    campos.Erros.AddRange(veiculoValidator.Validate(request).Errors.Select(e => e.ErrorMessage));

                var veiculo = new Veiculo
                {
                    EmpresaId = currentUser.EmpresaId,
                    Placa = placa,
                    NomeVeiculo = request.NomeVeiculo,
                    MarcaVeiculo = request.MarcaVeiculo,
                    Ano = request.Ano,
                    Quilometragem = request.Quilometragem,
                    CapacidadeTanque = request.CapacidadeTanque,
                    CategoriaVeiculoId = request.CategoriaVeiculoId,
                    DataInclusao = DateTime.Now
                };

                // Mesmo com erro, para a manutenção dele não ser acusada de placa inexistente.
                if (placa.Length > 0)
                    porPlaca[placa] = veiculo;
                if (campos.Erros.Count == 0)
                    analise.Veiculos.Add(veiculo);

                resultado.Add(Concluir(campos, $"{placa} {request.NomeVeiculo}"));
            }
        }

        // Dois nomes que só diferem no acento viram uma chave só; o ativo tem preferência.
        private async Task<Dictionary<string, CategoriaVeiculo>> CarregarCategoriasAsync()
            => (await categoriaRepository.GetAllAsync(currentUser.EmpresaId))
                .GroupBy(c => CamposDaLinha.Chave(c.Nome))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.Ativo).First());

        private static CategoriaVeiculo? ResolverCategoria(CamposDaLinha campos, Dictionary<string, CategoriaVeiculo> categorias)
        {
            if (campos.Texto(LayoutDaPlanilha.Categoria) is not { } nome)
                return null;

            if (!categorias.TryGetValue(CamposDaLinha.Chave(nome), out var categoria))
                campos.Erros.Add("Esta categoria de veículo não existe. Cadastre-a em \"Categorias de veículo\" ou corrija o nome.");
            else if (!categoria.Ativo)
                campos.Erros.Add($"A categoria \"{categoria.Nome}\" está inativa.");

            return categoria;
        }

        private async Task<Frota> CarregarFrotaAsync(Dictionary<string, Veiculo> porPlaca, List<CamposDaLinha> linhas)
        {
            var ids = linhas
                .Select(l => porPlaca.GetValueOrDefault(NormalizarPlaca(l.Texto(LayoutDaPlanilha.Placa)))?.Id ?? 0)
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            var tipos = (await tipoRepository.GetAllAsync(currentUser.EmpresaId))
                .GroupBy(t => CamposDaLinha.Chave(t.Nome))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.Ativo).First());

            var manutencoes = await manutencaoRepository.ListarDosVeiculosAsync(currentUser.EmpresaId, ids);
            return new Frota(porPlaca, tipos, manutencoes.ToLookup(m => m.VeiculoId));
        }

        private void AnalisarManutencoes(string aba, List<CamposDaLinha> linhas, Frota frota, AnaliseDaImportacao analise,
                                         Func<CamposDaLinha, TipoManutencao?, Manutencao> ler, Func<Manutencao, Manutencao, bool> ehAMesma)
        {
            var resultado = analise.Abas[aba] = [];
            var daPlanilha = new Dictionary<(Veiculo, int), List<(int Linha, Manutencao Manutencao)>>();

            foreach (var campos in linhas)
            {
                var placa = NormalizarPlaca(campos.Texto(LayoutDaPlanilha.Placa));
                var veiculo = ResolverVeiculo(campos, placa, frota);
                var tipo = ResolverTipo(campos, frota);
                var identificacao = $"{placa} {tipo?.Nome ?? campos.Texto(LayoutDaPlanilha.Tipo)}";
                var manutencao = ler(campos, tipo);
                campos.ExigirPreenchidos(LayoutDaPlanilha.Abas[aba]);

                if (campos.Erros.Count > 0 || veiculo is null || tipo is null)
                {
                    resultado.Add(Concluir(campos, identificacao));
                    continue;
                }

                manutencao.EmpresaId = currentUser.EmpresaId;
                manutencao.TipoManutencaoId = tipo.Id;
                manutencao.VeiculoId = veiculo.Id;
                manutencao.DataInclusao = DateTime.Now;
                if (veiculo.Id == 0)
                    manutencao.Veiculo = veiculo;

                if (frota.Manutencoes[veiculo.Id].Any(m => veiculo.Id > 0 && m.TipoManutencaoId == tipo.Id && ehAMesma(m, manutencao)))
                {
                    resultado.Add(Concluir(campos, identificacao, "Esta manutenção já está cadastrada."));
                    continue;
                }

                if (!daPlanilha.TryGetValue((veiculo, tipo.Id), out var anteriores))
                    daPlanilha[(veiculo, tipo.Id)] = anteriores = [];

                var repetida = anteriores.Find(a => ehAMesma(a.Manutencao, manutencao));
                if (repetida.Manutencao is not null)
                {
                    campos.Erros.Add($"Manutenção repetida: já está na linha {repetida.Linha}.");
                    resultado.Add(Concluir(campos, identificacao));
                    continue;
                }

                anteriores.Add((campos.Numero, manutencao));
                analise.Manutencoes.Add(new ManutencaoDaImportacao(manutencao, veiculo, tipo));
                resultado.Add(new LinhaAnalisada(campos.Numero, identificacao, SituacaoDaLinha.Nova, AvisosDaFeita(manutencao, veiculo)));
            }
        }

        private static Veiculo? ResolverVeiculo(CamposDaLinha campos, string placa, Frota frota)
        {
            if (placa.Length == 0)
                return null;

            if (!frota.PorPlaca.TryGetValue(placa, out var veiculo))
            {
                campos.Erros.Add($"O veículo {placa} não está cadastrado nem na aba \"{LayoutDaPlanilha.Veiculos}\".");
                return null;
            }

            Conferir(campos, () => RegrasDeVeiculo.ExigirAtivo(veiculo));
            return veiculo;
        }

        private static TipoManutencao? ResolverTipo(CamposDaLinha campos, Frota frota)
        {
            if (campos.Texto(LayoutDaPlanilha.Tipo) is not { } nome)
                return null;

            if (!frota.Tipos.TryGetValue(CamposDaLinha.Chave(nome), out var tipo))
                campos.Erros.Add("Este tipo de manutenção não existe. Cadastre-o em \"Tipos de manutenção\" ou corrija o nome.");
            else if (!tipo.Ativo)
                campos.Erros.Add($"O tipo de manutenção \"{tipo.Nome}\" está inativo.");

            return tipo;
        }

        private static Manutencao LerFeita(CamposDaLinha campos, TipoManutencao? tipo)
        {
            var feita = new Manutencao
            {
                Status = StatusManutencao.Realizada,
                QuilometragemRealizada = campos.Inteiro(LayoutDaPlanilha.Quilometragem),
                DataRealizacao = campos.Data(LayoutDaPlanilha.Data),
                Custo = campos.Decimal(LayoutDaPlanilha.Custo) is decimal custo ? Math.Round(custo, 2, MidpointRounding.AwayFromZero) : null,
                Observacao = LerObservacao(campos)
            };

            ExigirQuilometragem(campos, feita.QuilometragemRealizada, minimo: 1);

            if (feita.DataRealizacao > DateTime.Now.Date)
                campos.Erros.Add("A data do serviço não pode estar no futuro.");
            if (feita.DataRealizacao < DataMinima)
                campos.Erros.Add("A data do serviço parece inválida.");
            if (feita.Custo is < 0 or > CustoMaximo)
                campos.Erros.Add("O custo parece inválido.");

            return feita;
        }

        private static Manutencao LerAFazer(CamposDaLinha campos, TipoManutencao? tipo)
        {
            var aFazer = new Manutencao
            {
                Status = StatusManutencao.Pendente,
                QuilometragemPrevista = campos.Inteiro(LayoutDaPlanilha.QuilometragemPrevista),
                DataPrevista = campos.Data(LayoutDaPlanilha.Prazo),
                Observacao = LerObservacao(campos)
            };

            ExigirQuilometragem(campos, aFazer.QuilometragemPrevista, minimo: 1);

            if (aFazer.DataPrevista < DateTime.Now.Date)
                campos.Erros.Add("O prazo não pode estar no passado.");

            if (tipo is not null && campos.Erros.Count == 0)
                Conferir(campos, () => VencimentoDaManutencao.Exigir(tipo, aFazer.QuilometragemPrevista, aFazer.DataPrevista));

            return aFazer;
        }

        private static bool EhAMesmaFeita(Manutencao a, Manutencao b)
            => a.Status == StatusManutencao.Realizada
               && a.QuilometragemRealizada == b.QuilometragemRealizada
               && a.DataRealizacao?.Date == b.DataRealizacao?.Date;

        // A mesma régua da tela: duas pendentes do mesmo tipo não podem ter a mesma quilometragem.
        private static bool EhAMesmaAFazer(Manutencao a, Manutencao b)
            => a.Status == StatusManutencao.Pendente && a.QuilometragemPrevista == b.QuilometragemPrevista;

        private static IReadOnlyList<string> AvisosDaFeita(Manutencao manutencao, Veiculo veiculo)
            => manutencao.QuilometragemRealizada > veiculo.Quilometragem
                ? [$"O odômetro do veículo vai de {veiculo.Quilometragem} para {manutencao.QuilometragemRealizada} km."]
                : [];

        private async Task AnalisarMotoristasAsync(List<CamposDaLinha> linhas, AnaliseDaImportacao analise)
        {
            var resultado = analise.Abas[LayoutDaPlanilha.Motoristas] = [];

            if (currentUser.Role != Roles.Admin)
            {
                resultado.AddRange(linhas.Select(l => Concluir(l, "Motorista", "Só o Admin convida motoristas.")));
                return;
            }

            if (linhas.Count > LayoutDaPlanilha.LimiteDeConvites)
                throw new PlanilhaInvalidaException(
                    $"A aba \"{LayoutDaPlanilha.Motoristas}\" aceita até {LayoutDaPlanilha.LimiteDeConvites} pessoas por vez. Divida a planilha em partes.");

            var pendentes = linhas.Count == 0 ? [] : (await conviteRepository.GetAllAsync(currentUser.EmpresaId))
                .Where(c => c.UtilizadoEm is null && c.ExpiraEm >= DateTime.Now)
                .Select(c => c.Email)
                .ToHashSet();
            var linhaDoEmail = new Dictionary<string, int>();

            foreach (var campos in linhas)
            {
                var nome = campos.Texto(LayoutDaPlanilha.Nome) ?? string.Empty;
                var email = EmailNormalizado.De(campos.Texto(LayoutDaPlanilha.Email) ?? string.Empty);
                campos.ExigirPreenchidos(LayoutDaPlanilha.Abas[LayoutDaPlanilha.Motoristas]);

                if (nome.Length > 100)
                    campos.Erros.Add("Nome deve ter no máximo 100 caracteres.");
                if (campos.Erros.Count == 0)
                    campos.Erros.AddRange(conviteValidator
                        .Validate(new CriarConviteRequest { Email = email, Role = Roles.Motorista }).Errors.Select(e => e.ErrorMessage));
                if (email.Length > 0 && !linhaDoEmail.TryAdd(email, campos.Numero))
                    campos.Erros.Add($"E-mail repetido: já está na linha {linhaDoEmail[email]}.");

                string? motivo = null;
                if (campos.Erros.Count == 0)
                {
                    if (pendentes.Contains(email))
                        motivo = "Já existe um convite pendente para este e-mail.";
                    else if (await usuarioRepository.ExisteEmailAsync(email))
                        motivo = "Já existe um usuário com este e-mail.";
                    else
                        analise.Motoristas.Add(new MotoristaDaImportacao(campos.Numero, nome, email));
                }

                resultado.Add(Concluir(campos, $"{nome} ({email})", motivo));
            }
        }

        private static LinhaAnalisada Concluir(CamposDaLinha campos, string identificacao, string? motivoParaIgnorar = null)
        {
            identificacao = identificacao.Trim();
            if (identificacao.Length > 120)
                identificacao = $"{identificacao[..120]}…";

            if (campos.Erros.Count > 0)
                return new LinhaAnalisada(campos.Numero, identificacao, SituacaoDaLinha.Erro, [.. campos.Erros.Distinct()]);

            return motivoParaIgnorar is null
                ? new LinhaAnalisada(campos.Numero, identificacao, SituacaoDaLinha.Nova, [])
                : new LinhaAnalisada(campos.Numero, identificacao, SituacaoDaLinha.Ignorada, [motivoParaIgnorar]);
        }

        private static string? LerObservacao(CamposDaLinha campos)
        {
            var observacao = campos.Texto(LayoutDaPlanilha.Observacao);
            if (observacao?.Length > ObservacaoMaxima)
                campos.Erros.Add($"Observação deve ter no máximo {ObservacaoMaxima} caracteres.");

            return observacao;
        }

        private static void ExigirQuilometragem(CamposDaLinha campos, int? quilometragem, int minimo)
        {
            if (quilometragem < minimo || quilometragem > QuilometragemMaxima)
                campos.Erros.Add("A quilometragem parece inválida.");
        }

        private static void Conferir(CamposDaLinha campos, Action regra)
        {
            try
            {
                regra();
            }
            catch (InvalidOperationException ex)
            {
                campos.Erros.Add(ex.Message);
            }
        }

        private static string NormalizarPlaca(string? placa)
            => (placa ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty).ToUpperInvariant();
    }
}

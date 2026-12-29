using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Importacoes
{
    public sealed record ColunaDaImportacao(string Titulo, FormatoDeCelula Formato, bool Obrigatoria, string Instrucao, int Largura = 18, bool DependeDoTipo = false);

    public static class LayoutDaPlanilha
    {
        public const int TamanhoMaximo = 2 * 1024 * 1024;
        public const int LimiteDeLinhas = 1_000;
        public const int LimiteDeConvites = 50;

        public const string Veiculos = "Veículos";
        public const string ManutencoesFeitas = "Manutenções feitas";
        public const string ManutencoesAFazer = "Manutenções a fazer";
        public const string Motoristas = "Motoristas";

        /// <summary>Só orientam: a importação não as lê. O Excel não aceita ":" no nome da aba.</summary>
        public const string LeiaAntes = "Leia antes";
        public const string ConsultaDeTipos = "Consulta de tipos";
        public const string ConsultaDeCategorias = "Consulta de categorias";

        public const string Placa = "Placa";
        public const string Nome = "Nome";
        public const string Marca = "Marca";
        public const string Quilometragem = "Quilometragem";
        public const string CapacidadeDoTanque = "Capacidade do tanque (L)";
        public const string Ano = "Ano do modelo";
        public const string Categoria = "Categoria";
        public const string Tipo = "Tipo de manutenção";
        public const string Data = "Data";
        public const string Custo = "Custo";
        public const string QuilometragemPrevista = "Quilometragem prevista";
        public const string Prazo = "Prazo";
        public const string Observacao = "Observação";
        public const string Email = "E-mail";

        private static readonly ColunaDaImportacao ColunaDaPlaca =
            new(Placa, FormatoDeCelula.Texto, true, "ABC1D23 ou ABC1234, com ou sem hífen", 12);

        private static readonly ColunaDaImportacao ColunaDoTipo =
            new(Tipo, FormatoDeCelula.Texto, true, "Igual ao cadastrado no sistema. Copie da aba \"Consulta de tipos\"", 30);

        private static readonly ColunaDaImportacao ColunaDaObservacao =
            new(Observacao, FormatoDeCelula.Texto, false, "Até 500 caracteres", 40);

        public static readonly IReadOnlyDictionary<string, ColunaDaImportacao[]> Abas = new Dictionary<string, ColunaDaImportacao[]>
        {
            [Veiculos] =
            [
                ColunaDaPlaca,
                new(Nome, FormatoDeCelula.Texto, true, "O modelo. Exemplo: Strada Freedom", 28),
                new(Marca, FormatoDeCelula.Texto, true, "Exemplo: Fiat"),
                new(Quilometragem, FormatoDeCelula.Inteiro, true, "O que o odômetro marca hoje. Exemplo: 52000"),
                new(CapacidadeDoTanque, FormatoDeCelula.Inteiro, false, "De 1 a 2000. Some os tanques, se houver mais de um", 26),
                new(Categoria, FormatoDeCelula.Texto, false, "Igual à cadastrada no sistema. Copie da aba \"Consulta de categorias\"", 28),
                new(Ano, FormatoDeCelula.Inteiro, false, "Exemplo: 2022", 16)
            ],
            [ManutencoesFeitas] =
            [
                ColunaDaPlaca,
                ColunaDoTipo,
                new(Quilometragem, FormatoDeCelula.Inteiro, true, "A do dia do serviço"),
                new(Data, FormatoDeCelula.Data, true, "O dia do serviço. Exemplo: 23/12/2026", 14),
                new(Custo, FormatoDeCelula.Moeda, false, "Exemplo: 350,00"),
                ColunaDaObservacao
            ],
            [ManutencoesAFazer] =
            [
                ColunaDaPlaca,
                ColunaDoTipo,
                new(QuilometragemPrevista, FormatoDeCelula.Inteiro, false, "Veja na aba \"Consulta de tipos\" se o tipo pede", 24, DependeDoTipo: true),
                new(Prazo, FormatoDeCelula.Data, false, "Veja na aba \"Consulta de tipos\" se o tipo pede. Exemplo: 23/06/2027", 14, DependeDoTipo: true),
                ColunaDaObservacao
            ],
            [Motoristas] =
            [
                new(Nome, FormatoDeCelula.Texto, true, "Nome completo", 30),
                new(Email, FormatoDeCelula.Texto, true, "Recebe o convite para criar a conta. Só o Admin importa esta aba, até 50 por vez", 34)
            ]
        };
    }
}

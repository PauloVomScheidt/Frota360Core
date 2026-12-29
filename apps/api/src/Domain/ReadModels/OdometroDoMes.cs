namespace Frota360.Domain.ReadModels
{
    /// <summary>A maior leitura do odômetro em um mês, com as datas da primeira e da última leitura dele.</summary>
    public sealed record OdometroDoMes(int Ano, int Mes, int Quilometragem, DateTime Primeira, DateTime Ultima);
}

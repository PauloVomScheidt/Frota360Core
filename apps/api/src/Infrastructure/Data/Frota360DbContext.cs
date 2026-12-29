using Frota360.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Data
{
    public class Frota360DbContext(DbContextOptions<Frota360DbContext> options) : DbContext(options)
    {
        public DbSet<Empresa> Empresas { get; set; }
        public DbSet<Convite> Convites { get; set; }
        public DbSet<Veiculo> Veiculos { get; set; }
        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Rota> Rotas { get; set; }
        public DbSet<TipoManutencao> TiposManutencao { get; set; }
        public DbSet<Manutencao> Manutencoes { get; set; }
        public DbSet<Abastecimento> Abastecimentos { get; set; }
        public DbSet<TipoDespesa> TiposDespesa { get; set; }
        public DbSet<Despesa> Despesas { get; set; }
        public DbSet<Documento> Documentos { get; set; }
        public DbSet<CategoriaVeiculo> CategoriasVeiculo { get; set; }
        public DbSet<TipoCombustivel> TiposCombustivel { get; set; }
        public DbSet<Posto> Postos { get; set; }
        public DbSet<LogAuditoria> LogsAuditoria { get; set; }
        public DbSet<EnvioResumoSemanal> EnviosResumoSemanal { get; set; }

        /// <summary>
        /// Toda data persistida é gravada sem fuso, guardando o relógio de parede de Brasília.
        /// O <see cref="DataSemFusoConverter"/> explica por que o Kind precisa ser normalizado
        /// em vez de simplesmente escolhermos um tipo de coluna. Vale para <c>DateTime</c> e
        /// <c>DateTime?</c> de todas as entidades — não há exceção no modelo.
        /// </summary>
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>()
                .HaveColumnType("timestamp without time zone")
                .HaveConversion<DataSemFusoConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Empresa>(entity =>
            {
                entity.ToTable("Empresa");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Nome).HasMaxLength(150).IsRequired();
                entity.Property(e => e.CNPJ).HasMaxLength(14);
                entity.HasIndex(e => e.CNPJ).IsUnique().HasFilter("\"CNPJ\" IS NOT NULL");
                entity.Property(e => e.Ativo).HasDefaultValue(true);
                entity.ComplexProperty(e => e.Metas, metas =>
                {
                    var padrao = new MetasDosIndicadores();
                    metas.Property(m => m.ManutencaoNoPrazo).HasColumnName("MetaManutencaoNoPrazo").HasDefaultValue(padrao.ManutencaoNoPrazo);
                    metas.Property(m => m.KmSemRota).HasColumnName("MetaKmSemRota").HasDefaultValue(padrao.KmSemRota);
                    metas.Property(m => m.PrecoDoCombustivel).HasColumnName("MetaPrecoDoCombustivel").HasDefaultValue(padrao.PrecoDoCombustivel);
                    metas.Property(m => m.UsoDaFrota).HasColumnName("MetaUsoDaFrota").HasDefaultValue(padrao.UsoDaFrota);
                    metas.Property(m => m.CustoPorKm).HasColumnName("MetaCustoPorKm").HasDefaultValue(padrao.CustoPorKm);
                });
                entity.Property(e => e.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");
            });

            modelBuilder.Entity<Convite>(entity =>
            {
                entity.ToTable("Convite");
                entity.HasKey(c => c.Id);
                entity.Property(c => c.Email).HasMaxLength(150).IsRequired();
                entity.Property(c => c.Nome).HasMaxLength(100);
                entity.Property(c => c.Role).HasMaxLength(20).IsRequired();
                entity.Property(c => c.TokenHash).HasMaxLength(100).IsRequired();
                entity.HasIndex(c => c.TokenHash).IsUnique();
                entity.Property(c => c.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(c => c.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Usuario>()
                      .WithMany()
                      .HasForeignKey(c => c.CriadoPorUsuarioId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Veiculo>(entity =>
            {
                entity.ToTable("Veiculo");
                entity.HasKey(v => v.Id);

                entity.Property(v => v.NomeVeiculo).HasMaxLength(100).IsRequired();
                entity.Property(v => v.MarcaVeiculo).HasMaxLength(100).IsRequired();
                entity.Property(v => v.Placa).HasMaxLength(10).IsRequired();
                entity.Property(v => v.Quilometragem).HasDefaultValue(0);
                entity.Property(v => v.UltimoMotorista).HasMaxLength(100);
                entity.Property(v => v.Ativo).HasDefaultValue(true);
                entity.Property(v => v.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                entity.HasIndex(v => new { v.EmpresaId, v.Placa }).IsUnique();

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(v => v.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(v => v.Categoria)
                      .WithMany()
                      .HasForeignKey(v => v.CategoriaVeiculoId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CategoriaVeiculo>(entity =>
            {
                entity.ToTable("CategoriaVeiculo");
                entity.HasKey(c => c.Id);
                entity.Property(c => c.Nome).HasMaxLength(100).IsRequired();
                entity.Property(c => c.Ativo).HasDefaultValue(true);
                entity.Property(c => c.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");
                entity.HasIndex(c => new { c.EmpresaId, c.Nome }).IsUnique();

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(c => c.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Usuario>(entity =>
            {
                entity.ToTable("Usuario");
                entity.HasKey(u => u.Id);
                entity.Property(u => u.Nome).HasMaxLength(100).IsRequired();
                entity.Property(u => u.Email).HasMaxLength(150).IsRequired();
                entity.HasIndex(u => u.Email).IsUnique(); 
                entity.Property(u => u.SenhaHash).IsRequired();
                entity.Property(u => u.Role).HasMaxLength(20).IsRequired();
                entity.Property(u => u.Ativo).HasDefaultValue(true);
                entity.Property(u => u.RecebeResumoSemanal).HasDefaultValue(true);
                entity.Property(u => u.RefreshTokenHash).HasMaxLength(100);
                entity.HasIndex(u => u.RefreshTokenHash);
                entity.Property(u => u.ResetSenhaTokenHash).HasMaxLength(100);
                entity.HasIndex(u => u.ResetSenhaTokenHash);
                entity.Property(u => u.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Opcionais: quem não informou fica com nulo, e o índice filtrado deixa
                // esses de fora — só barra dois CPFs iguais na mesma empresa.
                entity.Property(u => u.CPF).HasMaxLength(11);
                entity.HasIndex(u => new { u.EmpresaId, u.CPF })
                      .IsUnique()
                      .HasFilter("\"CPF\" IS NOT NULL");

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(u => u.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Rota>(entity =>
            {
                entity.ToTable("Rota");
                entity.HasKey(r => r.Id);
                entity.Property(r => r.Ativo).HasDefaultValue(true);
                entity.Property(r => r.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Endereço formatado do Places é bem mais longo que o par Origem/Destino que
                // estes campos substituíram (100/150), daí os 250.
                entity.Property(r => r.EnderecoPartida).HasMaxLength(250).IsRequired();
                entity.Property(r => r.EnderecoChegada).HasMaxLength(250).IsRequired();
                entity.Property(r => r.ExplicacaoKmSemRota).HasMaxLength(200);

                // (9,6) cobre as duas faixas: 3 dígitos inteiros bastam para a longitude
                // (-180..180) e sobram para a latitude, e 6 casas dão ~11 cm de resolução.
                // Sem precisão explícita o Npgsql cria `numeric` sem limite.
                entity.Property(r => r.LatitudePartida).HasPrecision(9, 6);
                entity.Property(r => r.LongitudePartida).HasPrecision(9, 6);
                entity.Property(r => r.LatitudeChegada).HasPrecision(9, 6);
                entity.Property(r => r.LongitudeChegada).HasPrecision(9, 6);

                // Sem HasMaxLength de propósito: a polyline cresce com o tamanho do trajeto
                // e um teto arbitrário truncaria o traçado de uma viagem longa.
                entity.Property(r => r.PolylineCodificada);

                // "Quais veiculos estao rodando" roda em toda listagem de veiculo e no
                // dashboard. Substitui o indice de FK (EmpresaId) que o EF criava sozinho:
                // este o cobre como prefixo.
                entity.HasIndex(r => new { r.EmpresaId, r.Ativo, r.CodigoVeiculo });

                // RN22: no máximo uma rota aberta por veículo e por motorista. O handler dá a
                // mensagem amigável; os índices fecham a corrida entre duas aberturas simultâneas.
                entity.HasIndex(r => new { r.EmpresaId, r.CodigoVeiculo })
                      .IsUnique()
                      .HasFilter("\"Ativo\" AND \"DataFim\" IS NULL");
                entity.HasIndex(r => new { r.EmpresaId, r.CodigoMotorista })
                      .IsUnique()
                      .HasFilter("\"Ativo\" AND \"DataFim\" IS NULL");

                // O motorista é um Usuario. Restrict porque usuário nunca é excluído,
                // só desativado — o histórico de rotas fica inapagável por acidente.
                entity.HasOne(r => r.Motorista)
                      .WithMany()
                      .HasForeignKey(r => r.CodigoMotorista)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.Veiculo)
                      .WithMany()
                      .HasForeignKey(r => r.CodigoVeiculo);

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(r => r.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TipoManutencao>(entity =>
            {
                entity.ToTable("TipoManutencao");
                entity.HasKey(t => t.Id);
                entity.Property(t => t.Nome).HasMaxLength(100).IsRequired();
                entity.Property(t => t.Ativo).HasDefaultValue(true);
                entity.Property(t => t.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Nome unico por empresa: cada transportadora nomeia seus tipos como quiser
                entity.HasIndex(t => new { t.EmpresaId, t.Nome }).IsUnique();

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(t => t.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Manutencao>(entity =>
            {
                entity.ToTable("Manutencao");
                entity.HasKey(m => m.Id);
                entity.Property(m => m.Observacao).HasMaxLength(500);
                entity.Property(m => m.Custo).HasPrecision(10, 2);
                entity.Property(m => m.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Persistido como texto: o banco fica legivel e novos status nao dependem da ordem do enum
                entity.Property(m => m.Status)
                      .HasConversion<string>()
                      .HasMaxLength(20)
                      .IsRequired();

                // Consulta dominante da tela: pendencias de um veiculo
                entity.HasIndex(m => new { m.EmpresaId, m.VeiculoId, m.Status });

                // Custo de manutencao por periodo (tela de custos). O indice acima nao serve:
                // ele nao tem data. Filtrado porque so manutencao concluida tem DataRealizacao,
                // e as pendentes sao a maioria das linhas.
                entity.HasIndex(m => new { m.EmpresaId, m.DataRealizacao })
                      .HasFilter("\"DataRealizacao\" IS NOT NULL");

                entity.HasOne(m => m.Veiculo)
                      .WithMany()
                      .HasForeignKey(m => m.VeiculoId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(m => m.Tipo)
                      .WithMany()
                      .HasForeignKey(m => m.TipoManutencaoId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(m => m.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Abastecimento>(entity =>
            {
                entity.ToTable("Abastecimento");
                entity.HasKey(a => a.Id);

                entity.Property(a => a.Valor).HasPrecision(10, 2);
                // Tres casas nos dois: e o que a bomba mostra e como o posto precifica.
                entity.Property(a => a.Litros).HasPrecision(9, 3);
                entity.Property(a => a.ValorLitro).HasPrecision(8, 3);
                entity.Property(a => a.NotaFiscal).HasMaxLength(30).IsRequired();
                entity.Property(a => a.Frentista).HasMaxLength(100);
                entity.Property(a => a.Observacao).HasMaxLength(500);
                entity.Property(a => a.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Consulta dominante da tela: historico de um veiculo em ordem de data.
                entity.HasIndex(a => new { a.EmpresaId, a.VeiculoId, a.DataAbastecimento });

                // Recorte do motorista e o relatorio de gasto por motorista.
                entity.HasIndex(a => new { a.EmpresaId, a.MotoristaId, a.DataAbastecimento });

                entity.HasOne(a => a.Veiculo)
                      .WithMany()
                      .HasForeignKey(a => a.VeiculoId)
                      .OnDelete(DeleteBehavior.Restrict);

                // Excluir a rota nao pode levar junto o abastecimento: o gasto aconteceu de
                // verdade, e o vinculo com a viagem e so contexto.
                entity.HasOne(a => a.Rota)
                      .WithMany()
                      .HasForeignKey(a => a.RotaId)
                      .OnDelete(DeleteBehavior.SetNull);

                // Duas FKs para Usuario na mesma tabela: de quem e o gasto e quem digitou.
                // Ambas Restrict, entao nao ha ciclo de cascata.
                entity.HasOne(a => a.Motorista)
                      .WithMany()
                      .HasForeignKey(a => a.MotoristaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.Usuario)
                      .WithMany()
                      .HasForeignKey(a => a.UsuarioId)
                      .OnDelete(DeleteBehavior.Restrict);

                // Restrict nos dois: item de catalogo em uso nao e excluido, e inativado.
                entity.HasOne(a => a.TipoCombustivel)
                      .WithMany()
                      .HasForeignKey(a => a.TipoCombustivelId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.Posto)
                      .WithMany()
                      .HasForeignKey(a => a.PostoId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(a => a.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TipoCombustivel>(entity =>
            {
                entity.ToTable("TipoCombustivel");
                entity.HasKey(t => t.Id);
                entity.Property(t => t.Nome).HasMaxLength(100).IsRequired();
                entity.Property(t => t.Ativo).HasDefaultValue(true);
                entity.Property(t => t.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Nome unico por empresa, como nos demais catalogos.
                entity.HasIndex(t => new { t.EmpresaId, t.Nome }).IsUnique();

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(t => t.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Posto>(entity =>
            {
                entity.ToTable("Posto");
                entity.HasKey(p => p.Id);
                entity.Property(p => p.Nome).HasMaxLength(100).IsRequired();
                entity.Property(p => p.Cnpj).HasMaxLength(18);
                entity.Property(p => p.Cidade).HasMaxLength(100);
                entity.Property(p => p.Ativo).HasDefaultValue(true);
                entity.Property(p => p.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                entity.HasIndex(p => new { p.EmpresaId, p.Nome }).IsUnique();

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(p => p.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TipoDespesa>(entity =>
            {
                entity.ToTable("TipoDespesa");
                entity.HasKey(t => t.Id);
                entity.Property(t => t.Nome).HasMaxLength(100).IsRequired();
                entity.Property(t => t.Ativo).HasDefaultValue(true);
                entity.Property(t => t.ExigeMotorista).HasDefaultValue(false);
                entity.Property(t => t.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Nome unico por empresa, como no catalogo de manutencao
                entity.HasIndex(t => new { t.EmpresaId, t.Nome }).IsUnique();

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(t => t.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Despesa>(entity =>
            {
                entity.ToTable("Despesa");
                entity.HasKey(d => d.Id);

                entity.Property(d => d.Valor).HasPrecision(10, 2);
                entity.Property(d => d.Observacao).HasMaxLength(500);
                entity.Property(d => d.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Consulta dominante da tela e a perna de despesa do read model de custos.
                entity.HasIndex(d => new { d.EmpresaId, d.VeiculoId, d.DataDespesa });

                // Filtro por motorista na tela de custos: diferente da manutencao, a despesa
                // tem dono quando e uma multa.
                entity.HasIndex(d => new { d.EmpresaId, d.MotoristaId, d.DataDespesa });

                // Todas Restrict: despesa e historico financeiro e nao pode sumir em cascata.
                entity.HasOne(d => d.Veiculo)
                      .WithMany()
                      .HasForeignKey(d => d.VeiculoId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(d => d.Tipo)
                      .WithMany()
                      .HasForeignKey(d => d.TipoDespesaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(d => d.Motorista)
                      .WithMany()
                      .HasForeignKey(d => d.MotoristaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(d => d.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Documento>(entity =>
            {
                entity.ToTable("Documento", t => t.HasCheckConstraint(
                    "CK_Documento_UmDono", "num_nonnulls(\"VeiculoId\", \"MotoristaId\") = 1"));
                entity.HasKey(d => d.Id);

                entity.Property(d => d.Tipo).HasConversion<string>().HasMaxLength(20);
                entity.Property(d => d.Descricao).HasMaxLength(100);
                entity.Property(d => d.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                entity.HasIndex(d => new { d.EmpresaId, d.DataVencimento });

                entity.HasIndex(d => new { d.EmpresaId, d.VeiculoId })
                      .IsUnique()
                      .HasFilter("\"Tipo\" = 'Licenciamento'");
                entity.HasIndex(d => new { d.EmpresaId, d.MotoristaId })
                      .IsUnique()
                      .HasFilter("\"Tipo\" = 'Cnh'");

                entity.HasOne(d => d.Veiculo)
                      .WithMany()
                      .HasForeignKey(d => d.VeiculoId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(d => d.Motorista)
                      .WithMany()
                      .HasForeignKey(d => d.MotoristaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(d => d.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<EnvioResumoSemanal>(entity =>
            {
                entity.ToTable("EnvioResumoSemanal");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.DataInclusao).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");
                entity.HasIndex(e => new { e.UsuarioId, e.Semana }).IsUnique();

                entity.HasOne<Usuario>()
                      .WithMany()
                      .HasForeignKey(e => e.UsuarioId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<LogAuditoria>(entity =>
            {
                entity.ToTable("LogAuditoria");
                entity.HasKey(l => l.Id);

                entity.Property(l => l.UsuarioNome).HasMaxLength(100).IsRequired();
                entity.Property(l => l.UsuarioEmail).HasMaxLength(150).IsRequired();
                entity.Property(l => l.UsuarioRole).HasMaxLength(20).IsRequired();
                entity.Property(l => l.Entidade).HasMaxLength(40).IsRequired();
                entity.Property(l => l.Acao).HasMaxLength(30).IsRequired();
                entity.Property(l => l.Descricao).HasMaxLength(300).IsRequired();
                entity.Property(l => l.IpOrigem).HasMaxLength(45); // comporta IPv6
                entity.Property(l => l.DataHora).HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'");

                // Um índice por consulta real da tela: a listagem, o histórico de um
                // registro e o histórico de uma pessoa.
                entity.HasIndex(l => new { l.EmpresaId, l.DataHora });
                entity.HasIndex(l => new { l.EmpresaId, l.Entidade, l.EntidadeId });
                entity.HasIndex(l => new { l.EmpresaId, l.UsuarioId, l.DataHora });

                // Restrict nos dois: a trilha é histórico e não pode ser apagada em cascata
                // por uma operação sobre a empresa ou o usuário.
                entity.HasOne<Empresa>()
                      .WithMany()
                      .HasForeignKey(l => l.EmpresaId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Usuario>()
                      .WithMany()
                      .HasForeignKey(l => l.UsuarioId)
                      .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}

# Modelo de Dados

PostgreSQL 17, mapeado pelo Entity Framework Core. O schema é versionado por migrations em `apps/api/src/Infrastructure/Migrations` e aplicado automaticamente no boot em produção.

## Diagrama entidade-relacionamento

Toda entidade de negócio carrega `EmpresaId`; para legibilidade, as relações com `EMPRESA` aparecem só nas tabelas principais.

```mermaid
erDiagram
    EMPRESA ||--o{ USUARIO : "tem"
    EMPRESA ||--o{ VEICULO : "tem"
    EMPRESA ||--o{ CONVITE : "emite"
    EMPRESA ||--o{ LOG_AUDITORIA : "registra"
    USUARIO ||--o{ ROTA : "dirige (motorista)"
    USUARIO ||--o{ ENVIO_RESUMO_SEMANAL : "recebe"
    CATEGORIA_VEICULO |o--o{ VEICULO : "agrupa"
    VEICULO ||--o{ ROTA : "percorre"
    VEICULO ||--o{ MANUTENCAO : "recebe"
    TIPO_MANUTENCAO ||--o{ MANUTENCAO : "classifica"
    VEICULO ||--o{ ABASTECIMENTO : "recebe"
    USUARIO ||--o{ ABASTECIMENTO : "é dono do gasto"
    ROTA |o--o{ ABASTECIMENTO : "durante"
    TIPO_COMBUSTIVEL ||--o{ ABASTECIMENTO : "classifica"
    POSTO ||--o{ ABASTECIMENTO : "local"
    VEICULO ||--o{ DESPESA : "recebe"
    TIPO_DESPESA ||--o{ DESPESA : "classifica"
    USUARIO |o--o{ DESPESA : "responsável (opcional)"
    VEICULO |o--o{ DOCUMENTO : "do veículo"
    USUARIO |o--o{ DOCUMENTO : "ou do motorista"

    EMPRESA {
        int Id PK
        string Nome
        string CNPJ "único, opcional"
        bool Ativo
    }
    USUARIO {
        int Id PK
        int EmpresaId FK
        string Nome
        string Email "único global"
        string SenhaHash
        string Role "Admin, Supervisor, Operador, Motorista"
        string CPF "único por empresa, opcional"
        date DataNascimento "opcional"
        bool Ativo
        bool RecebeResumoSemanal
        string RefreshTokenHash
        string ResetSenhaTokenHash
    }
    ENVIO_RESUMO_SEMANAL {
        int Id PK
        int UsuarioId FK
        datetime Semana "única por usuário"
    }
    CONVITE {
        int Id PK
        int EmpresaId FK
        string Email
        string Nome "opcional"
        string Role
        string TokenHash "único"
        datetime ExpiraEm
        datetime UtilizadoEm
    }
    VEICULO {
        int Id PK
        int EmpresaId FK
        string NomeVeiculo
        string MarcaVeiculo
        string Placa "única por empresa"
        int Quilometragem "odômetro, só avança"
        int Ano "do modelo, opcional"
        int CapacidadeTanque "litros, opcional"
        int CategoriaVeiculoId FK "opcional"
        string UltimoMotorista
        datetime DataUltimaViagem
        bool Ativo
    }
    ROTA {
        int Id PK
        int CodigoMotorista FK
        int CodigoVeiculo FK
        bool Ativo
        datetime DataInicio
        datetime DataFim
        int KmInicial
        int KmFinal
        int KmPercorrido
        string EnderecoPartida
        string EnderecoChegada
        decimal LatitudePartida
        decimal LongitudePartida
        decimal LatitudeChegada
        decimal LongitudeChegada
        int DistanciaMetros
        int DuracaoEstimadaSegundos
        string PolylineCodificada
        datetime DataCalculoRota
        string ExplicacaoKmSemRota "opcional"
        int KmSemRotaExplicado "opcional"
    }
    TIPO_MANUTENCAO {
        int Id PK
        string Nome "único por empresa"
        int IntervaloKm
        int IntervaloMeses
        bool Ativo
    }
    MANUTENCAO {
        int Id PK
        int VeiculoId FK
        int TipoManutencaoId FK
        int QuilometragemPrevista "opcional"
        date DataPrevista
        string Status "Pendente, Realizada, Cancelada"
        int QuilometragemRealizada
        date DataRealizacao
        decimal Custo
    }
    ABASTECIMENTO {
        int Id PK
        int VeiculoId FK
        int MotoristaId FK
        int UsuarioId FK "quem lançou"
        int RotaId FK "opcional"
        int TipoCombustivelId FK
        int PostoId FK
        decimal Litros
        decimal ValorLitro
        decimal Valor "calculado"
        int Odometro
        string NotaFiscal
        string Frentista
        date DataAbastecimento
        datetime ConferidoEm "opcional"
    }
    TIPO_COMBUSTIVEL {
        int Id PK
        string Nome "único por empresa"
        bool Ativo
    }
    POSTO {
        int Id PK
        string Nome "único por empresa"
        string Cnpj
        string Cidade
        bool Ativo
    }
    DESPESA {
        int Id PK
        int VeiculoId FK
        int TipoDespesaId FK
        int MotoristaId FK "opcional"
        decimal Valor
        date DataDespesa
        date DataOcorrencia "opcional, com hora"
    }
    DOCUMENTO {
        int Id PK
        string Tipo "Licenciamento, Seguro, Cnh ou Outro"
        int VeiculoId FK "um dos dois"
        int MotoristaId FK "um dos dois"
        string Descricao "opcional"
        date DataVencimento
    }
    TIPO_DESPESA {
        int Id PK
        string Nome "único por empresa"
        bool Ativo
        bool ExigeMotorista
    }
    LOG_AUDITORIA {
        long Id PK
        int EmpresaId FK
        int UsuarioId
        string UsuarioNome
        string UsuarioEmail
        string UsuarioRole
        string Entidade
        string Acao
        int EntidadeId
        string Descricao
        string Alteracoes "diff em JSON"
        datetime DataHora
        string IpOrigem
    }
```

## As entidades

| Entidade | Papel no domínio |
| :---- | :---- |
| `Empresa` | O tenant. Tudo pertence a uma empresa. Guarda também as metas dos cinco indicadores (`MetaManutencaoNoPrazo`, `MetaKmSemRota`, `MetaPrecoDoCombustivel`, `MetaUsoDaFrota`, `MetaCustoPorKm`). |
| `Usuario` | Quem entra no sistema. **O motorista é um usuário com papel `Motorista`** — não existe tabela de motoristas ([ADR-003](ADR-003-Motorista-e-um-Usuario)). |
| `Convite` | Porta de entrada: e-mail, papel e o hash do token, com validade de 7 dias. |
| `Veiculo` | A frota. `Quilometragem` é o odômetro, que só avança. |
| `CategoriaVeiculo` | Catálogo que agrupa veículos parecidos. Semeado com seis. |
| `Rota` | Uma viagem: motorista, veículo, odômetro inicial e final, endereços e, opcionalmente, o traçado calculado. |
| `TipoManutencao` / `Manutencao` | Catálogo e agenda de manutenção preventiva. |
| `Abastecimento` | Apontamento fiscal de combustível. Separa **o dono do gasto** (`MotoristaId`) de **quem lançou** (`UsuarioId`). |
| `TipoCombustivel` / `Posto` | Catálogos do abastecimento. |
| `TipoDespesa` / `Despesa` | Custos avulsos (pedágio, multa, IPVA, seguro). |
| `Documento` | Vencimento de um documento, de um veículo ou de um motorista. |
| `LogAuditoria` | Trilha somente-inclusão de toda escrita. Nome, e-mail e papel do autor ficam copiados na linha, para o histórico não mudar de sentido se a pessoa for renomeada. |
| `EnvioResumoSemanal` | Uma linha por usuário e semana, gravada antes do envio do resumo por e-mail. Impede que ele saia duas vezes ([ADR-016](ADR-016-Resumo-semanal-por-email)). |

## O que não é coluna

Alguns dados aparecem na tela mas são calculados na leitura, de propósito: guardar uma cópia faria o valor envelhecer.

| Dado | Calculado a partir de |
| :---- | :---- |
| Veículo "em rota" | Existe rota ativa sem data de fim para o veículo |
| Manutenção "atrasada" / "vencendo", km e dias restantes | Quilometragem e data previstas comparadas ao odômetro atual e à data de hoje |
| Custo consolidado | União, na consulta, de `Abastecimento.Valor`, `Manutencao.Custo` (só realizadas) e `Despesa.Valor` — não há tabela de custos ([ADR-005](ADR-005-Custos-como-read-model)) |
| Consumo (km/l) | Odômetro e litros dos abastecimentos do veículo, tanque a tanque |
| Avisos do abastecimento | Litros, odômetro e data comparados à capacidade do tanque e aos outros abastecimentos do veículo |
| Km sem rota registrada | Km inicial de cada rota comparado ao maior km final anterior do veículo; só a explicação é gravada, na rota seguinte |
| Manutenção no prazo | Km e data em que foi feita comparados aos previstos; o odômetro de um mês passado é a maior leitura até o fim dele |

O contrário também acontece: `Rota.KmPercorrido` **é** gravado, porque é fato histórico da viagem e não muda depois do encerramento. Já `Abastecimento.Valor` é gravado, mas sempre recalculado pelo servidor (litros × R$/l).

## Restrições garantidas pelo banco

| Tabela | Restrição | Regra |
| :---- | :---- | :---- |
| `Usuario` | Único em `Email` | RN04 |
| `Usuario` | Único em `(EmpresaId, CPF)` quando o CPF existe | RN03 |
| `Veiculo` | Único em `(EmpresaId, Placa)` | RN02 |
| `Empresa` | Único em `CNPJ` quando existe | — |
| `Convite` | Único em `TokenHash` | RN20 |
| `Rota` | Único em `(EmpresaId, CodigoVeiculo)` e em `(EmpresaId, CodigoMotorista)` enquanto a rota está aberta | RN22 |
| `EnvioResumoSemanal` | Único em `(UsuarioId, Semana)` | RN25 |
| `Documento` | Único por veículo no licenciamento e por motorista na CNH; exige exatamente um dono | RN27 |
| Catálogos (`CategoriaVeiculo`, `TipoManutencao`, `TipoDespesa`, `TipoCombustivel`, `Posto`) | Único em `(EmpresaId, Nome)` | — |
| `Rota`, `Manutencao`, `Abastecimento`, `Despesa` | Chaves estrangeiras `Restrict` para veículo e usuário | RN08 — histórico não some em cascata |
| `Abastecimento.RotaId` | Chave estrangeira `SetNull` | Excluir a rota não apaga o gasto |

Os índices únicos são compostos com `EmpresaId`: a mesma placa ou o mesmo CPF podem existir em empresas diferentes. A exceção é o e-mail, que identifica a pessoa no login, antes de haver empresa no contexto.

O handler verifica a unicidade antes de gravar para devolver uma mensagem clara (422); o índice cobre a corrida entre duas gravações simultâneas.

## Tipos e convenções

| Dado | Tipo no banco |
| :---- | :---- |
| Dinheiro | `numeric(10,2)` |
| Litros e R$/litro | `numeric(9,3)` e `numeric(8,3)` |
| Coordenadas | `numeric(9,6)` (~11 cm de resolução) |
| Datas | `timestamp without time zone`, **em hora de Brasília** ([ADR-009](ADR-009-Hora-local-de-Brasilia)) |
| Status da manutenção | Texto (`Pendente`, `Realizada`, `Cancelada`) |
| Id da auditoria | `bigint` |

E-mails são normalizados (caixa e espaços) antes de gravar e de consultar, porque o PostgreSQL compara texto diferenciando maiúsculas.

## Índices de consulta

Além dos únicos, há índices para as consultas que mais rodam:

* `Rota (EmpresaId, Ativo, CodigoVeiculo)` — saber quais veículos estão em rota a cada listagem.
* `Manutencao (EmpresaId, VeiculoId, Status)` — pendências por veículo.
* `Abastecimento` e `Despesa` por `(EmpresaId, VeiculoId, Data)` e `(EmpresaId, MotoristaId, Data)` — filtros da tela e do custo.
* `LogAuditoria` por `(EmpresaId, DataHora)`, `(EmpresaId, Entidade, EntidadeId)` e `(EmpresaId, UsuarioId, DataHora)` — as três consultas da tela de auditoria.

## Migrations

```powershell
cd apps/api
dotnet ef migrations add <Nome> --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

Em desenvolvimento a aplicação é manual; em produção as migrations rodam no boot, com novas tentativas enquanto o banco não responde. Toda mudança de schema ganha um teste na suíte de integração, que roda contra um PostgreSQL real ([Testes e Qualidade](Testes-e-Qualidade)).

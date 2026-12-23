# Frota360 — API

API REST de gestão de frotas multi-tenant, em .NET 10, EF Core e PostgreSQL 17. Cada empresa só enxerga os próprios dados: o `EmpresaId` vem sempre do JWT.

> Todos os comandos e caminhos deste README são relativos a `apps/api/`.

## Onde está cada coisa

| Para saber… | Leia |
|---|---|
| Endpoints, papéis e formato das respostas | [Referência da API](https://github.com/PauloVomScheidt/Frota360Core/wiki/Referencia-da-API) |
| Requisitos e regras de negócio | [Requisitos](https://github.com/PauloVomScheidt/Frota360Core/wiki/Requisitos) |
| Domínio e decisões em profundidade | [docs/contexto-api.md](../../docs/contexto-api.md) |
| Camadas e convenções de código | [CLAUDE.md](CLAUDE.md) |
| Produção | [docs/deploy.md](../../docs/deploy.md) |
| O front que consome a API | [apps/web](../web/README.md) |

## Como rodar

Pré-requisitos: .NET 10 SDK, a ferramenta `dotnet-ef` e Docker.

```powershell
docker compose -f ../../docker-compose.yml up -d     # PostgreSQL 17 na porta 5432

copy src/Api/appsettings.example.json src/Api/appsettings.Development.json
dotnet user-secrets set "Jwt:Key" "uma-chave-secreta-com-pelo-menos-32-caracteres" --project src/Api
dotnet ef database update --project src/Infrastructure --startup-project src/Api

dotnet run --project src/Api                           # http://localhost:5062
dotnet run --project src/Api --launch-profile https    # também em https://localhost:7271, que o front usa
```

A documentação interativa fica em `/scalar/v1`, só em desenvolvimento.

Não há usuário semeado. Com `Backoffice:ApiKey` configurada e a API no ar, `./scripts/seed-dev.ps1`, na raiz do monorepo, cria uma empresa com um Admin e um Motorista.

## Configuração

O `appsettings.json` é versionado e não leva segredo. Os de ambiente são ignorados pelo Git. Segredos ficam em `dotnet user-secrets` no desenvolvimento e em variáveis de ambiente (`Jwt__Key`) na produção.

| Chave | Para que serve |
|---|---|
| `ConnectionStrings:DefaultConnection` | Conexão com o PostgreSQL |
| `Jwt:Key` | Assinatura do token. Obrigatória, com 32 caracteres ou mais: sem ela a API não inicia |
| `Jwt:Issuer` / `Jwt:Audience` | Emissor e audiência do JWT |
| `Cors:AllowedOrigins` | Origens liberadas |
| `Frontend:BaseUrl` | Base dos links de convite e de redefinição de senha |
| `Backoffice:ApiKey` | Protege o provisionamento de empresas. Sem ela, o endpoint responde 401 |
| `Resend:ApiKey` / `Resend:From` | Envio de e-mail. Sem a chave, o e-mail só aparece no log |
| `GoogleRoutes:ApiKey` | Cálculo de trajeto. Sem ela, esse cálculo responde 422 |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Destino da telemetria. Vazia, nada é exportado |

## Testes

```powershell
dotnet test                                                         # as três suítes; exige Docker
dotnet test --filter "FullyQualifiedName~ManutencaoHandlersTests"   # uma classe
../../scripts/cobertura-api.ps1 -Abrir                              # relatório de cobertura; reprova abaixo de 75%
```

| Suíte | O que cobre |
|---|---|
| `Frota360.Tests` | Regras de negócio, sem banco |
| `Frota360.Api.Tests` | Camada HTTP e injeção de dependência |
| `Frota360.IntegrationTests` | Repositórios contra um PostgreSQL descartável |

## Migrations

```powershell
dotnet ef migrations add <Nome> --project src/Infrastructure --startup-project src/Api
```

Em desenvolvimento, aplique com `dotnet ef database update`. Em produção, elas rodam na inicialização.

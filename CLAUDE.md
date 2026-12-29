# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Monorepo do **Frota360** — sistema de gestão de frotas multi-tenant por empresa. Reúne a API REST .NET 10 e o front-end React que a consome, que antes viviam em repositórios separados (`Frota360`/`Rota360` e `Frota360Web`).

**Escreva tudo em português**: classes, métodos, DTOs, comentários, logs, textos de UI e mensagens de resposta.

## Mapa do repositório

```
apps/
├── api/                   backend .NET 10 — autocontido
│   ├── CLAUDE.md          ← convenções do backend
│   ├── Frota360.slnx
│   ├── Dockerfile
│   ├── src/{Domain,Application,Infrastructure,Api}
│   └── tests/Frota360.Tests
└── web/                   front React 19 + Vite — autocontido
    ├── CLAUDE.md          ← convenções do front
    ├── package.json
    └── src/
docs/
├── RFC_Gerenciador_Frotas.md     RFC do TCC — documento histórico, congelado em 22/12/2026; não atualizar
├── img/rfc/               capturas de tela usadas na wiki e no RFC (refazer com Playwright quando a tela mudar)
├── logo/                  logo e símbolo em SVG, para uso fora do sistema
├── contexto-api.md        contexto profundo do backend
├── contexto-web.md        contexto profundo do front (tela a tela, cache keys, endpoints)
└── deploy.md              roteiro de produção (EC2 + Docker Compose) e ensaio local
infra/grafana/             painel e regras de alerta do Grafana, aplicados por scripts/grafana-provisionar.ps1
wiki/                      fonte da Wiki do GitHub — uma página por .md, publicada pelo wiki.yml
.github/workflows/ci.yml   CI — jobs `api`, `web`, `docker`, `sonar` (SonarCloud) e `deploy` (só em push na main)
.github/workflows/deploy.yml CD — GHCR + OIDC + SSM na EC2 e S3/CloudFront; chamado pelo ci.yml ou à mão (rollback)
.github/workflows/wiki.yml publica wiki/ (+ docs/img/rfc → imagens/) na Wiki a cada push na main
infra/systemd/            timer do systemd que faz o backup do Postgres na EC2 (instalado pelo deploy)
scripts/backup-postgres.sh dump do Postgres para o S3, a cada 6 h; restauração em docs/deploy.md
scripts/deploy-ec2.sh      roda NA EC2, chamado pelo deploy.yml: pull + up --wait, e volta a versão se a nova não subir
docker-compose.yml         banco de desenvolvimento
docker-compose.prod.yml    stack de produção (db + api + caddy)
docker-compose.local.yml   override que ensaia a stack de produção sem domínio
Caddyfile / Caddyfile.local  proxy reverso — produção e ensaio
.env.example               modelo da configuração de produção
```

Cada app é independente: comandos rodam de dentro dele, e os caminhos nos seus `CLAUDE.md`, `.slnx`, `.csproj` e `Dockerfile` são relativos à raiz do próprio app.

**Antes de mexer em código, leia o `CLAUDE.md` do app**: [apps/api/CLAUDE.md](apps/api/CLAUDE.md) ou [apps/web/CLAUDE.md](apps/web/CLAUDE.md). Este arquivo cobre só o que é transversal aos dois — e as três seções abaixo (navegação, documentação, contrato) valem para os dois lados, não estão repetidas lá.

## Convenções de Codigo

Incluir a menor quantidade possivel de comentarios, o codigo de ser autoexplicativo, limpo e facil de entender, somente quando for essencial para o entendimento de alguma configuração ou regra de negocio não explicita

## Commits

Só commitar quando o usuário pedir o commit explicitamente ("pode commitar", "faz o commit"). Fora isso, efetuar as alterações e parar aí.

- **Não sugerir nem oferecer commit, push ou PR**, nem perguntar se deve fazê-los.
- Pedir a branch ou a **mensagem** de commit não é pedir o commit: criar a branch, entregar o texto e não commitar.
- Pedido que admite duas leituras não é explícito: não commitar.
- A autorização vale só para aquele commit, não para os próximos.

A `main` é a única branch de longa duração — a `develop` foi aposentada em 13/11/2026. Branch nova sai da `main` e volta a ela por PR.

## Navegação de código

Para perguntas estruturais (como X funciona, o que chama Y, o que quebra se eu mudar Z),
use `codegraph_explore` em vez de Grep/Read. O índice está sempre atualizado.

Vale para os dois apps.

## Documentação

Após todas as alterações realizadas, atualizar as documentações de contexto, `CLAUDE.md` e README para refletir as mudanças. Documentação de contexto é obrigatória para qualquer alteração estrutural, regra de negócio ou endpoint novo.

O aprofundamento vive em `docs/contexto-api.md` e `docs/contexto-web.md` — atualize o lado correspondente, e **os dois** quando a mudança atravessa a fronteira (endpoint, envelope, papel, regra de negócio visível na tela).

**A Wiki é a visão para fora** (cliente, parceiro, quem chega ao projeto) e vive em `wiki/`. Requisitos (RF/RNF) e regras numeradas (RN01–RN40, citadas no código pelo número) têm como fonte `wiki/Requisitos.md`: mudou requisito, regra numerada, endpoint, decisão de arquitetura ou o processo de deploy/testes, atualize a página correspondente no mesmo PR. Decisão nova vira um ADR (`wiki/ADR-0NN-*.md` + linha em `Decisoes-de-Arquitetura.md`). **Nunca edite pela interface da Wiki** — o `wiki.yml` espelha a pasta e apaga o que não estiver nela. Regras de formato em `wiki/README.md`.

## O contrato entre API e front

O motivo de os dois viverem no mesmo repositório: mudança de um lado quase sempre exige mexer no outro **no mesmo commit**.

| Ponto de contato | Backend (`apps/api`) | Front (`apps/web`) |
|---|---|---|
| Envelope de resposta | `ApiResponse<T>` montado no controller (`Sucesso`/`Mensagem`/`Dados`/`Erros`) | `unwrap()` em `src/api/http.ts` desempacota `dados` e lança `ApiError` |
| Tipos dos DTOs | `src/Application/DTOs/**` | `src/api/types.ts` — **mantido à mão**, não gerado. Campo derivado na leitura (`Atrasada`/`KmRestantes`/`DiasRestantes` da manutenção, `EmRota` do veículo) entra só no `*Response`, nunca no `*Request` |
| Papéis | `Roles` em `src/Domain` (`Admin`, `Supervisor`, `Operador`, `Motorista`, + a constante `Roles.Gestao`) + `[Authorize(Roles = ...)]` nos controllers. **Exclusão acompanha edição**: todo `DELETE` das telas de gestão é `Admin,Supervisor`; `Roles.Admin` sozinho só em usuários, convites e auditoria | `pode.*` em `src/auth/permissions.ts` — espelho apenas para esconder ações; **o servidor é a autoridade** |
| Auditoria | `LogAuditoria` (append-only) alimentada por `IAuditoriaService.RegistrarAsync` em cada handler de escrita; vocabulário fechado em `AcoesAuditoria`/`EntidadesAuditadas` | `pode.verAuditoria` (só Admin) + `AuditoriaPage`; as uniões `EntidadeAuditada`/`AcaoAuditoria` em `types.ts` espelham as constantes do Domain — **mexeu numa, mexa na outra** |
| Paginação | `ResultadoPaginado<T>` (`src/Domain/Common`) dentro de `ApiResponse<T>.Dados`. **Seis endpoints paginam** — `/auditoria`, `/custo` e, desde 04/09/2026, as quatro listas transacionais (`/abastecimento`, `/despesa`, `/manutencao`, `/rota`), estas **obrigatoriamente**. Todo request de listagem implementa `IRequestPaginado` e valida por `AplicarRegrasDePaginacao` (teto de 100) | `ResultadoPaginado<T>` em `types.ts` + `Paginacao` de `components/Table.tsx`. **Duas paginações convivem**: `usePaginacaoServidor` nas seis acima, `usePaginacao` (corte no cliente) nas dez listas limitadas pela frota e pela equipe |
| Rodapé de totais | `GET /abastecimento/resumo` e `GET /despesa/resumo` devolvem `{quantidade, valorTotal}` do **filtro inteiro**, com `COUNT`+`SUM` no banco; `GET /rota/resumo` faz o mesmo para km. ⚠️ O resumo do abastecimento obedece ao **mesmo recorte de motorista** da listagem | "N lançamentos · Total: R$ X" vem daí, **nunca de somar a página** — foi o que motivou os endpoints. A chave de cache carrega só o recorte, então virar de página não a invalida |
| Segundo eixo (Motorista) | além da rota, vale no **abastecimento** e no **`/rota/resumo`** (o km do mês em `/minhas-rotas` é só o dele), e o eixo é `MotoristaId` (de quem é o gasto), não `UsuarioId` (quem digitou): `GetAllAbastecimentosHandler` sobrescreve o filtro com o token, e lançamento de outro motorista devolve `null` → 404. No create ele lança sempre em si mesmo e, com rota aberta, só no veículo dela (422) | a lista já vem recortada — a tela não filtra por dono e esconde "Quem lançou"; o campo motorista vira `disabled` com o próprio nome, e o select de veículo mostra só o da rota ativa |
| Dashboard | `GET /manutencao/resumo` (gestão) conta atrasadas/vencendo em memória sobre as pendentes — "vencendo" usa `RegrasDeManutencao.FaixaAvisoKm` (500) ou `FaixaAvisoDias` (15), o que vier primeiro | `FAIXA_AVISO` e `FAIXA_AVISO_DIAS` em `lib/manutencao.ts` são os **mesmos números**, e `ordenarPorUrgencia` espelha `OrdenarPorUrgencia` da API — mexeu num, mexa no outro. O dashboard não soma nada: KPIs e alertas saem de `/custo/resumo`, `/rota/resumo`, `/manutencao/resumo` e `/veiculo`. A exceção é a **ordem por urgência** das manutenções, feita no cliente (`useFilaDeManutencao`): `GET /manutencao` ordena por km previsto |
| Consumo (km/l) | derivado no read model, método **tanque a tanque**: `(max−min do odômetro) ÷ (litros − os do primeiro)`. Nulo com menos de dois abastecimentos. O filtro de origem é ignorado | `/custos` mostra o KPI e a coluna; `/abastecimentos` estima ao vivo no formulário a partir de `['abastecimentos','doVeiculo',id]`. **Dois km na tela de custos** — o detalhe de cada KPI diz de onde o seu vem |
| Custos | **três origens, e só uma tem tabela** — `ICustoRepository` é read model e une `Abastecimento.Valor` + `Manutencao.Custo` (só `Realizada` com custo) + `Despesa.Valor` na leitura. `OrigemCusto` no Domain é o discriminador. A categoria do abastecimento é a constante `"Combustível"`, **não** o nome do tipo | a união `OrigemCusto` em `types.ts` espelha o enum — **mexeu numa, mexa na outra**. `/custos` é só gestão; `['custos']` é invalidada por abastecimento, manutenção, **despesa** e **encerramento de rota** (o km é o denominador do R$/km) |
| Despesa | custo avulso (pedágio, multa, IPVA) — **a única origem cuja tabela é fonte de verdade**, com CRUD e auditoria. Veículo obrigatório; motorista opcional, **salvo quando `TipoDespesa.ExigeMotorista`** (RN21, 422 no create e no update) | `/despesas` e `/tipos-despesa` são só gestão; a exclusão sai de `pode.excluir` (Admin e Supervisor), como nas demais telas |
| Condutor no momento (RN26) | `GET /rota/condutor` cruza veículo e momento com as rotas. **00:00 em `DataInicio`/`DataFim` quer dizer "só o dia"** (rota anterior a 23/12/2026) e rebaixa a resposta para `Possivel`. `Despesa.DataOcorrencia` é a hora da infração, opcional | "Identificar condutor" em `/despesas`; as rotas usam `datetime-local`. A união `SituacaoDoCondutor` espelha o enum — **mexeu numa, mexa na outra** |
| Km sem rota (RN31) | `GET /rota/intervalos` calcula na leitura (`IntervalosSemRota`, tolerância de 10 km); `PUT /rota/{id}/intervalo` grava a explicação na rota **seguinte**, e ela só vale enquanto o km do intervalo for o mesmo | aba e faixa em `/rotas` e `pode.explicarKmSemRota` (Admin e Supervisor). **O km de abertura e o de encerramento começam vazios**: não volte a sugeri-los. Quem mexe no odômetro invalida `['rotas','intervalos']` |
| Manutenção no prazo (RN32) | `GET /indicador/manutencao` calcula na leitura (`ManutencaoNoPrazo`), com o mês passado reconstruído pelas leituras de odômetro; a meta fica em `Empresa.Metas` | `/indicadores` só exibe; percentual nulo é "—", nunca zero. A união `SituacaoNoPrazo` espelha o enum — **mexeu numa, mexa na outra** |
| Demais indicadores (RN34 a RN37) | `/indicador/{km-sem-rota,combustivel,uso,custo-por-km}`, calculados na leitura em `UseCases/Indicadores`. As cinco metas vivem em `Empresa.Metas` e vão juntas em `PUT /indicador/metas` (só Admin). Sem dado, nulo | `/indicadores` é um painel e o detalhe tem endereço próprio; cada indicador é uma `DefinicaoDoIndicador` em `lib/indicador.ts`. O mês vai na URL. `staleTime: 0` no lugar de invalidar em cada tela |
| Rendimento por posto (RN40) | `rendimento` em `/indicador/combustivel` (`RendimentoPorPosto`): seis meses, cada veículo contra ele mesmo nos outros postos, mínimo de 10 trechos e diferença de 5% | segundo bloco de `/indicadores/combustivel`, só exibe. A união `SituacaoDoRendimento` espelha o enum — **mexeu numa, mexa na outra** |
| Pontos a conferir (RN38) | `PontosAConferir` (`UseCases/Conferencia`) é a regra única do que falta em cada número: `GET /custo/conferencia` e `pontosAConferir` nos cinco indicadores, com o texto pronto. Sem nota nem percentual | `components/PontosAConferir` exibe; o link de cada tipo sai de `lib/conferencia.ts` e abre a tela já filtrada pela URL. A união `TipoDePontoAConferir` espelha o enum — **mexeu numa, mexa na outra** |
| Dossiê do veículo (RN39) | `GET /veiculo/{id}/dossie?interno=`: custo e observação só com `interno=true`, e nunca nome de motorista. ⚠️ `PUT /veiculo` sem `ano` o apaga | `/veiculos/:id/dossie`; o PDF é a impressão do navegador (`@media print`). A versão interna soma `/custo/resumo` e `/custo/conferencia` |
| Documentos (RN27) | `Documento` é de um veículo **ou** de um motorista. A situação sai na leitura (`DocumentoMappings.Situacao`): vale no dia do vencimento, avisa a 30 dias, `SemAviso` se o dono saiu da operação. Renovar é o `PUT` da data. Da CNH, só a validade | `/documentos` (gestão; escrita Admin e Supervisor), bloco no dashboard e `validadeCnh` em `/perfil`. As uniões `TipoDocumento` e `SituacaoDoDocumento` e o `FAIXA_AVISO_DOCUMENTO` espelham o Domain — **mexeu numa, mexa na outra** |
| Abastecimento | apontamento **fiscal**: combustível, posto, litros, R$/litro, odômetro e nota fiscal, todos obrigatórios (frentista é opcional). `Valor` é **derivado** — `Math.Round(litros × valorLitro, 2)` no handler — e **não entra no request** | o campo de total é `readOnly` e só espelha o cálculo; o corpo não o envia. Litros e R$/litro dividem uma célula na tabela |
| Abastecimento fora do padrão (RN29) | `RegrasDeConsumo` avalia tanque, ordem e salto do odômetro e consumo **na leitura**, com limites fixos, e nunca bloqueia; só `ConferidoEm` é gravado, e a correção o zera. `Avisos` e `aConferir` são só da gestão; `GET /abastecimento/conferencia` é de todos. ⚠️ `PUT /veiculo` sem `capacidadeTanque` a apaga | a tela só exibe os textos da API: aviso no formulário, etiqueta e faixa de pendentes na lista, e "Marcar como conferido" por `pode.conferirAbastecimento`. Salvar veículo invalida `['abastecimentos']` |
| Categoria de veículo (RN33) | `CategoriaVeiculo`, catálogo semeado com 6; `Veiculo.CategoriaVeiculoId` é opcional. Leitura só da gestão. ⚠️ `PUT /veiculo` sem `categoriaVeiculoId` a apaga | `/categorias-veiculo` (`pode.editarCategoriasVeiculo`), campo e filtro em `/veiculos` e filtro em `/custos`. O motorista vê o nome por `categoriaNome`, sem ler o catálogo |
| Catálogos de abastecimento | `TipoCombustivel` (semeado por `TiposCombustivelPadrao`) e `Posto` (a rede credenciada — **sem** seed). ⚠️ Os dois controllers têm `[Authorize]` na classe e `Roles` só nas ações de escrita: o motorista **lê** os catálogos para lançar | `/tipos-combustivel` e `/postos` são telas de Admin/Supervisor (`pode.editarTiposCombustivel`, `pode.editarPostos`), mas a leitura da API é aberta — `AbastecimentosPage` busca os dois sem `enabled` |
| Odômetro | **três** fluxos o avançam (rota, manutenção e **abastecimento**) e nenhum o retrocede — nem a exclusão do lançamento | quem mexe no odômetro invalida `['veiculos']` **e** `['manutencoes']`; o abastecimento agora é um deles, e invalida **quatro** chaves |
| Veículo inativo (RN23) | `Veiculo.Ativo`, mudado pelo `PUT`. Inativo não recebe rota, abastecimento nem manutenção (`RegrasDeVeiculo.ExigirAtivo`, 422); **despesa sim**. As pendências dele somem da fila e do resumo | formulários usam `veiculosParaLancar`; filtros e a despesa usam `OpcoesDeVeiculo`, com os inativos num grupo no fim. Dashboard conta só ativos |
| Vencimento da manutenção (RN24) | `QuilometragemPrevista` é `int?`. O intervalo do tipo diz o que é obrigatório: só meses → prazo; só km → km; os dois → os dois; nenhum → ao menos um (`VencimentoDaManutencao.Exigir`, 422) | `vencimentoExigido` em `lib/vencimento.ts` espelha a regra nos dois formulários — **mexeu numa, mexa na outra**. Sem km, `kmRestantes` é `null` e tudo segue o prazo |
| Próxima manutenção | `Proxima` no corpo de `/concluir`, opcional: conclui e agenda num só `SaveChanges`, ou recusa as duas | a **sugestão é do front** (`lib/proximaManutencao.ts`): realizado + `intervaloKm`/`intervaloMeses`; desmarcar a caixa é não enviar o campo. Em "Nova manutenção" a sugestão é outra (`lib/previsaoDeManutencao.ts`): `GET /manutencao/ultima` + intervalo, ou o próximo múltiplo no odômetro |
| Manutenção em lote (RN28) | `POST /manutencao/lote` (agendar) e `/lote/realizadas` (já feitas), tudo ou nada, até 200 veículos; **sem entidade de lote**. O corpo leva `valorTotal`, e `RegrasDeLote.DividirNota` calcula o custo de cada um | `LoteDeManutencao` em `/manutencoes`; `dividirNota` em `lib/loteDeManutencao.ts` espelha a divisão — **mexeu numa, mexa na outra**. Em data passada o km não é sugerido |
| Resumo semanal (RN25) | `ResumoSemanalWorker` (Api) envia às segundas, a partir das 7h, a Admin e Supervisor ativos (`Roles.RecebemResumoSemanal`); sem pendência de manutenção nem de documento, nada sai. Os documentos vão só em contagem, sem nomes. Reserva em `EnvioResumoSemanal` **antes** do envio. Ligado só em Production (`ResumoSemanal:Habilitado` decide no lugar) | a caixa fica em `/perfil` (`pode.receberResumoSemanal`) e vai em `PUT /usuario/perfil` como `recebeResumoSemanal`; ausente mantém. `DescreverPrazo` da API espelha `detalheDaManutencao` |
| Exportação | `GET /{custo,abastecimento,despesa,manutencao}/exportar`, só gestão: `.xlsx` do filtro inteiro, teto de 10.000 linhas (422). **Única resposta de sucesso fora do envelope** | `baixarPlanilha` converte o erro de Blob para o envelope; `BotaoExportar` nas quatro telas |
| Importação (RN30) | `GET /importacao/modelo`, `POST /importacao/conferir` e `POST /importacao`: o arquivo é reenviado e reanalisado na gravação, e uma linha com erro barra tudo. ⚠️ `LeitorDePlanilha` trata o `.xlsx` como hostil e **não** usa o Open XML SDK para ler | `/importar`; `pode.importarPlanilha` (Admin e Supervisor), com a aba de motoristas só para o Admin. `SituacaoDaLinhaImportada` e `TAMANHO_MAXIMO_DA_PLANILHA` espelham a API — **mexeu numa, mexa na outra** |
| Motorista | **é o próprio `Usuario`** com `Role = Motorista` (não há entidade `Motorista`); `Rota.CodigoMotorista` referencia `Usuario`, e o escopo de `/rota/minhas` sai do `sub` do token. Lê veículos e manutenções (sem `Custo`) | as entradas `pode.ver*` são **por tela** e o guarda `RequirePode` as aplica na rota; `rotaInicial(role)` é o destino de todo redirecionamento |
| Multi-tenant | `EmpresaId` vem da claim `empresaId` do JWT. O **nome** da empresa sai no `SessaoResponse.NomeEmpresa` (login, refresh, aceite), no `PerfilResponse` e no `POST /convite/consultar` (anônimo) | transparente — o cliente nunca envia id de empresa. `nomeEmpresa` fica no `StoredUser` e aparece no topo do menu, em `/perfil` e na tela de aceite de convite |
| Erro de regra de negócio | `throw new InvalidOperationException("texto ao usuário")` → 422. ⚠️ Exceção com `DbException`/`TimeoutException` na causa (banco fora do ar) vira **503** com mensagem genérica — o EF entrega a queda do banco no mesmo tipo | mensagem exibida literalmente via `mensagensDeErro()` |
| Endereço da rota | `EnderecoPartida`/`EnderecoChegada` (250) na entidade `Rota` — **substituíram `Origem`/`Destino`, que foram removidos** em 08/09/2026. As quatro coordenadas são `decimal?` no request e `decimal` na entidade; `DataCalculoRota` nula é o discriminador de "sem traçado" | `enderecoPartida`/`enderecoChegada` em `RotaRequest` (`types.ts`) — herdados por `RotaResponse`, `CriarRotaRequest` e `AbrirMinhaRotaRequest`, então a troca alcança `/rotas`, `/minhas-rotas` e o aviso de rota ativa em `/abastecimentos` |
| Traçado da rota | `DistanciaMetros`/`DuracaoEstimadaSegundos`/`PolylineCodificada` são **opcionais no request** e vêm do cliente — recalcular no salvamento seria uma segunda chamada cobrada. `DataCalculoRota` **não** entra no request: o handler a carimba, e só quando a distância chega. No update, traçado só é sobrescrito se `DistanciaMetros` vier no corpo | `TrajetoRota` chama `POST /rota/calcular` e escreve o resultado no `form`, que o envia no salvamento existente. A chave `['rota','calculo',…]` carrega as 4 coordenadas com `staleTime: Infinity` — **cada cálculo é cobrado** |
| Chaves do Google Maps | **duas chaves distintas, nunca a mesma**: a da **Routes API** é de servidor e vive em `GoogleRoutes:ApiKey` (`GoogleRoutes__ApiKey` em produção), lida pelo `GoogleRoutesSettings` de `src/Domain/Common` — restrita por IP | `VITE_GOOGLE_MAPS_KEY` (Maps JavaScript + Places API New) em `.env.local`, gitignored. **O Vite a embute no bundle**: é pública por construção, e a única proteção é a restrição por referenciador HTTP no console do Google |
| URL da API | dev: `https://localhost:7271` / `http://localhost:5062`; prod: `api.frota360app.com.br` atrás do Caddy | `VITE_API_URL` — **sempre terminando em `/api/v1`**, porque os módulos de `src/api` chamam caminhos relativos sobre o `baseURL`. Vazio, o `http.ts` lança no boot |
| CORS | origem liberada: `http://localhost:5173` | `npm run dev` usa porta fixa 5173 por causa disso |

**Ao criar ou alterar um endpoint, o roteiro completo é:** controller + handler + validator + teste → `docs/contexto-api.md` → `apps/web/src/api/<recurso>.ts` e `types.ts` → `docs/contexto-web.md` (mapa de endpoints §6.5 e cross-invalidation §6.4) → tela.

`npm run gen:api` (em `apps/web/`) regenera só `src/api/schema.d.ts` a partir do OpenAPI e **exige a API rodando** — ele não atualiza `types.ts`.

## Subir o sistema

O banco é **PostgreSQL 17** e roda em container — suba antes dos dois terminais:

```powershell
docker compose up -d             # postgres:17 na 5432, banco `frota360`
```

Dois terminais:

```powershell
cd apps/api
dotnet run --project src/Api     # http://localhost:5062 → /scalar/v1
```

```powershell
cd apps/web
npm install
npm run dev                      # http://localhost:5173 (porta fixa — origem liberada no CORS)
```

Num banco zerado não há usuários: provisione uma empresa pelo backoffice da API (`POST /backoffice/empresa`) e abra o `linkConvite` retornado — ele cai em `/convite?token=...`.

Para poupar esse passo em dev, `./scripts/seed-dev.ps1` faz o bootstrap inteiro (empresa + Admin + Motorista, senha `SenhaForte123`). É re-executável e não toca em outras empresas — só o `-Recriar` é destrutivo. Com `-SomenteConvite` ele para depois de criar a empresa e imprime o link do convite do Admin sem aceitá-lo — o fluxo de um cliente novo, que serve também para produção (`-ApiUrl` + `-BackofficeKey`). Fora de produção o e-mail não sai: o `LogEmailService` só o escreve no log da API.

Para apresentação, `./scripts/seed-demo.ps1` popula uma empresa **vazia** (local ou produção, via `-ApiUrl`) com 4 meses de operação simulada pela API pública — frota, motoristas, rotas, abastecimentos tanque a tanque, manutenções e despesas, terminando com alertas no dashboard e duas rotas abertas. Entra com o Admin da empresa; os convites mandam e-mail de verdade, então os usuários saem de `-EmailBase` com subendereçamento (`fulano+motorista1@...`). Rode antes com `-Simular`. Para trazer até hoje uma empresa já populada, `-Continuar`: encerra as rotas esquecidas abertas e segue do odômetro, do tanque e das preventivas que estão no banco (com `-Simular`, só lê).

**Antes de criar qualquer dado de teste, leia `dados-teste/credenciais.md`** (gitignored). O banco local já tem uma empresa populada, com 4 meses de operação e um usuário de cada papel: **reaproveite-a** para testar no navegador, em vez de provisionar outra empresa ou rodar o seed do zero. Se os dados estiverem velhos (dashboard do mês vazio), atualize com `seed-demo.ps1 -Continuar`. Só crie uma empresa nova se o arquivo não existir, se o login falhar ou se o teste exigir uma empresa vazia; nesse caso, anote as credenciais no mesmo arquivo. Nunca aponte essas credenciais para produção.

**Para popular a base local de teste, pode comentar o rate limiting**: comente `app.UseRateLimiter();` em `apps/api/src/Api/Program.cs`, reinicie a API, popule, teste e **restaure a linha antes de terminar** — `git diff apps/api/src/Api/Program.cs` tem de sair vazio. Nunca em produção nem em commit. O `seed-demo.ps1` ainda espera 320 ms entre chamadas por causa desse limite: para ganhar tempo, rode uma cópia temporária dele com a espera zerada. Se a API local tiver `Resend:ApiKey`, os convites mandam e-mail de verdade; suba com `dotnet run --project src/Api -- --Resend:ApiKey=` para só registrá-los no log.

Para ver métricas, traces e logs da API: `docker compose --profile observabilidade up -d` sobe um Grafana local em `localhost:3000`, e `dotnet run --project src/Api --launch-profile observabilidade` exporta para ele. Em produção o destino é o Grafana Cloud ([ADR-011](wiki/ADR-011-Observabilidade-com-OpenTelemetry.md)). Painel e alertas são código em `infra/grafana/`: mudou métrica ou rótulo na API, confira as consultas de lá e rode `./scripts/grafana-provisionar.ps1` de novo — **não edite pela interface do Grafana**.

Os demais comandos (build, testes, migrations, lint) estão no `CLAUDE.md` de cada app.

O **Playwright MCP** está registrado no escopo `user` (todas as suas sessões, em qualquer projeto) para verificação visual do front — o que fazer com ele, e o atalho de testar CSS sem subir o sistema inteiro, está em [apps/web/CLAUDE.md](apps/web/CLAUDE.md) (§ Comandos).

## CI

`.github/workflows/ci.yml`, em PR e push para `main`. Três jobs — `api`, `web` e
`docker` —, e os ids dos jobs são os nomes dos required checks. Um quarto, `sonar`, roda depois de
`api` e `web` com os artefatos de cobertura deles e envia a análise ao SonarCloud (projeto único
`PauloVomScheidt_Frota360Core`); não é required check. Quatro coisas a lembrar ao mexer:

- **Não adicione filtro de path.** `on.<evento>.paths` impede o workflow de rodar, e um required
  check que nunca reporta trava o PR para sempre. Se algum dia precisar pular job, use um job de
  detecção + `if:` — job pulado por `if:` conta como satisfeito; workflow que não roda, não.
- **O job `docker` planta iscas antes do build.** Num clone limpo os arquivos que o
  `.dockerignore` exclui não existem, então a verificação passaria vazia. Mexeu no
  `.dockerignore` ou no `Dockerfile`? Confira que a asserção ainda reprova quando deve — a
  receita está no README.
- **O Sonar lê os caminhos de dentro dos relatórios de cobertura.** O OpenCover da API grava
  caminho absoluto (igual em todo runner) e o `lcov.info` do front sai relativo à **raiz do
  monorepo** por causa do `projectRoot: '../..'` no `vite.config.ts`. Mexeu em algum dos dois?
  A cobertura some do SonarCloud em silêncio, sem quebrar job nenhum.
- **O job `api` reprova abaixo de 75% de linhas no backend.** Quem calcula é
  `scripts/cobertura-api.ps1 -SomenteRelatorio` (as três suítes somadas pelo ReportGenerator) —
  o mesmo script que gera o número local, então os dois não divergem. O Sonar mede ~2 pontos
  abaixo: ele conta como linha descoberta o inicializador de propriedade dos DTOs
  (`= string.Empty`), que o coverlet não instrumenta.

Detalhe do lado da API (por que não há `services: postgres`) em
[docs/contexto-api.md](docs/contexto-api.md) (§ Testes).

**CD: todo push na `main` que passa por `api`, `web` e `docker` vai para produção.** O job `deploy`
do `ci.yml` chama o `deploy.yml` (reusable), que também roda à mão com o SHA anterior para
rollback. Três coisas a lembrar ao mexer:

- **O environment se chama `production` porque a role da AWS exige.** A trust policy de
  `frota360-deploy` só aceita o `sub`
  `repo:PauloVomScheidt@171389553/Frota360Core@1348478208:environment:production` — **com os IDs
  numéricos**, que é o formato que o GitHub envia; o formato só com nomes é recusado. Os valores
  (role, instância, bucket, CloudFront, chave do Maps) são *variables* desse environment, não secrets.
- **Permissão nova num job do `deploy.yml` precisa subir também no job `deploy` do `ci.yml`**,
  que é o teto do que o workflow chamado pode pedir.
- **Merge na `main` é deploy.** Migration destrutiva (remover ou renomear coluna) não tem
  rollback pelo pipeline — o rollback troca a imagem, não o schema.

## Produção

O deploy é uma EC2 única com Docker Compose (API + Postgres + Caddy) e o front estático em
S3/CloudFront. O roteiro está em [docs/deploy.md](docs/deploy.md); o **porquê** de cada decisão,
em [docs/contexto-api.md](docs/contexto-api.md) (§ Deploy).

Três coisas que valem para qualquer mudança:

- **A stack de produção tem ensaio local.** `docker-compose.local.yml` sobe exatamente a mesma
  configuração trocando só o Caddyfile e buildando a imagem em vez de baixá-la do GHCR (o
  `.env.local` precisa de `API_TAG=local`), sem exigir domínio. Mexeu em compose, Dockerfile ou
  pipeline de middleware? Ensaie antes — depois do merge já é produção.
- **O `ForwardedHeaders` depende da sub-rede do compose.** Se mudar `172.28.0.0/16` em
  `docker-compose.prod.yml`, mude `ProxyReverso__RedeConfiavel` junto — senão a auditoria volta
  a gravar o IP do proxy, em silêncio.
- **Nada de segredo em arquivo versionado.** `appsettings.json` é a base sem segredo e vai para
  a imagem; os de ambiente são gitignored e excluídos pelo `.dockerignore`. Em produção tudo vem
  do `.env` da instância (modelo em `.env.example`).
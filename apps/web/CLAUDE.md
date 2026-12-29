# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with the **front-end** of the Frota360 monorepo (`apps/web/`).

Front React 19 + Vite do Frota360 — sistema de gestão de frotas multi-tenant por empresa (motoristas / veículos / rotas / manutenções preventivas). **Escreva tudo em português**: componentes, comentários, textos de UI e documentação.

A raiz do repositório tem seu próprio [CLAUDE.md](../../CLAUDE.md), que cobre o que é transversal aos dois apps e vale aqui sem repetição: **navegação de código** (use `codegraph_explore` para perguntas estruturais), **política de documentação** (atualizar contexto/CLAUDE/README após qualquer alteração) e — o mais relevante — o **contrato entre API e front** (envelope de resposta, tipos dos DTOs, matriz de papéis, portas/CORS). Leia antes de qualquer mudança que atravesse a fronteira; este arquivo cobre só o front.

**Todos os comandos abaixo rodam a partir de `apps/web/`.**

A referência detalhada e autoritativa de comportamento tela a tela, convenções de API e cache keys do React Query é [docs/contexto-web.md](../../docs/contexto-web.md) — documento único de contexto do front (carrega também o mapa de endpoints em §6.5, as inconsistências conhecidas em §10 e a infraestrutura de testes em §11). Leia antes de qualquer mudança não trivial numa página. Este arquivo cobre só comandos e arquitetura transversal, para não duplicar aquele documento.

## Comandos

```powershell
npm run dev      # Vite em http://localhost:5173 (porta fixa — é a origem liberada no CORS da API)
npm run build    # tsc -b (type-check) + vite build
npm run lint     # oxlint
npm run test     # Vitest, uma passada (jsdom + Testing Library + MSW)
npm run test:watch                      # Vitest em modo watch
npm run test:cov # Vitest + cobertura v8 → coverage/ (text, html, lcov); reprova abaixo de 50% de linhas
npm run gen:api  # regenera src/api/schema.d.ts a partir do OpenAPI — exige a API rodando localmente
```

Um arquivo só: `npx vitest run src/pages/LoginPage.test.tsx` (ou um trecho do nome). Não há atalho de lint/typecheck por arquivo — nem o oxlint nem o `tsc -b` têm modo single-file útil aqui. Os testes estão dentro de `src/`, então o `tsc -b` do build também os type-checa.

### Testes — Vitest

A infraestrutura vive em `src/test/` e o detalhe está em [docs/contexto-web.md §11](../../docs/contexto-web.md). O essencial:

- Teste fica **ao lado do arquivo testado** (`LoginPage.test.tsx` junto de `LoginPage.tsx`) e importa `describe`/`it`/`expect` de `vitest` explicitamente — não há `globals`.
- Tela se renderiza com **`renderizar(ui, { rota, papel })`** de `src/test/renderizar.tsx`: `QueryClient` novo por teste (`retry: false`), `MemoryRouter` e, com `papel`, a sessão gravada pelo `tokenStorage.setSession` de verdade. Devolve também o `user` do user-event.
- **HTTP é sempre MSW**, nunca `vi.mock` do axios — assim `http.ts`, `unwrap()` e os interceptors entram no teste. Os catálogos (veículos, motoristas, tipos de combustível/manutenção/despesa, postos) já têm handler padrão em `src/test/servidor.ts`; o resto se declara com **`capturar(metodo, caminho, responder)`** de `src/test/capturar.ts`, que devolve as chamadas recebidas (`params` e `corpo` já lidos) para o teste conferir o que a tela enviou. ⚠️ Request sem handler **reprova o teste** (`onUnhandledFrame: 'error'` — no MSW 3 a opção perdeu o nome antigo `onUnhandledRequest`). ⚠️ O **último** handler registrado vence: sobrescrever o que o `montar()` do teste já registrou exige registrar depois dele.
- O `setup.ts` faz polyfill de `showModal`/`close` do `<dialog>` (o jsdom não tem) — `FormDialog` e `ConfirmDialog` funcionam nos testes e se buscam por `getByRole('dialog' | 'alertdialog', { name })`.
- Google Maps se substitui com `vi.mock('../lib/googleMaps', () => import('../test/googleMapsFalso'))`, e `CampoEndereco`/`MapaRota` com `../test/mapaFalso` — o `TrajetoRota` roda de verdade, com `POST /rota/calcular` no MSW.
- Navegação se confere com a sonda `RotaAtual` (`src/test/RotaAtual.tsx`) posta como rota `*` ao lado da tela. `renderizar` aceita `rota: { pathname, state }` (chegada por redirecionamento) e `roteador: false` (para o `App`, que tem o próprio `BrowserRouter`).
- Dados falsos saem das fábricas de `src/test/fabricas.ts` (`fabricarVeiculo({ placa: 'XYZ' })` etc.), não de objeto literal montado no teste.
- `VITE_API_URL` dos testes é fixa no `vite.config.ts` (`http://localhost:3000/api/v1`) — o modo `test` não lê `.env.development`. ⚠️ É a **mesma origem** da página do jsdom de propósito: o jsdom aplica CORS ao XHR, e com `withCredentials` uma resposta do MSW sem `Access-Control-*` chega ao axios como "Network Error". Não aponte para outro host.
- O fuso dos testes é fixo em `America/Sao_Paulo` (`TZ` no mesmo `env`), o da API (§10 do contexto). Teste que depende de "hoje" congela o relógio com `vi.useFakeTimers({ toFake: ['Date'] })` + `vi.setSystemTime(...)`, com datas montadas em hora local (`new Date(2026, 10, 12, 23, 30)`).
- Bug achado por teste **não se corrige no mesmo passo**: o teste fica como `it.fails` com um comentário `// BUG:` explicando. Quando o código é corrigido, o `it.fails` reprova e lembra de virar `it`.
- A cobertura conta **todo** `src/**` (arquivo sem teste entra com 0%), menos `main.tsx`, `schema.d.ts`, `vite-env.d.ts` e o próprio `src/test/`. **Está em 93,19% de linhas** (12/11/2026), com `coverage.thresholds.lines = 50`: abaixo disso `npm run test:cov` sai com erro e o job `web` do CI reprova. O relatório navegável é `coverage/index.html`, gerado pelo mesmo comando.
- Tela nova de catálogo (nome + ativo, inativar pela linha) usa a suíte `testarCatalogo` de `src/test/suiteCatalogo.tsx` em vez de reescrever a bateria. Se o catálogo for **só** nome + situação, a tela também não se reescreve: é uma configuração do `CatalogoSimples` (abaixo).
- ⚠️ No **Git Bash** (`cd /c/...`) o Vitest falha com "failed to find the runner": o drive em minúsculo faz o módulo carregar duas vezes. Rode do PowerShell ou de um caminho `C:\`.

### Verificação visual — Playwright

**Os testes rodam em jsdom, que não calcula layout — `npm run test`, `build` e `lint` não provam que a tela ficou certa**: nada aqui detecta um modal fora do lugar, um grid que não colapsa ou um anel de foco no elemento errado. Para isso há o **Playwright MCP**, registrado neste repositório:

```powershell
claude mcp list          # confere se `playwright` aparece Connected
claude mcp get playwright
```

**Escopo `user`** — vale para as suas sessões em **todos os projetos** desta máquina, gravado na raiz de `~/.claude.json`. Duas ressalvas: **não vai para quem clonar o repo** (não existe `.mcp.json` versionado — isso seria `--scope project`), e **não aparece numa sessão que já estava aberta antes da instalação**, porque os servidores MCP são carregados na inicialização; nesse caso `claude --continue` retoma a conversa com o servidor já disponível.

Se `claude mcp list` não listar o `playwright`, registre com:

```powershell
claude mcp add --scope user playwright -- npx github:microsoft/playwright-mcp
```

⚠️ A precedência é **local > project > user**. Uma entrada `local` sobrevivente sombreia a global e faz o escopo `user` parecer quebrado dentro daquele projeto — `claude mcp get playwright` diz qual está valendo.

**Quando usar.** Qualquer mudança que só se julga olhando: layout, posicionamento, rolagem, foco, responsividade, estado visual. Foi assim que apareceram os dois defeitos de diálogo documentados no Design system — o `margin` zerado pelo preflight do Tailwind e o foco pousando no contêiner de rolagem; nenhum dos dois quebra o build.

**Duas rotas, e a mais barata quase nunca é o app inteiro:**

1. **Página isolada com o CSS compilado.** Para um bug que é só de CSS, monte um `.html` no scratchpad que faça `<link>` para `apps/web/dist/assets/index-*.css` (o bundle já tem o preflight do Tailwind + o design system) e renderize só o componente em questão. Dispensa API, banco e login, e o `boundingBox()` do elemento dá número em vez de impressão — foi o que provou que o diálogo saía em `x:0, y:0` e passou a sair centrado.
2. **App de verdade**, quando o que se testa é o fluxo (salvar, 422, recorte por papel): exige o Postgres (`docker compose up -d` na raiz), a API (`dotnet run --project src/Api` em `apps/api/`) e `npm run dev`. Os logins de cada papel, com dados já populados, estão em `dados-teste/credenciais.md`, na raiz (gitignored); sem esse arquivo, o `./scripts/seed-dev.ps1` provisiona `admin@dev.com` / `SenhaForte123`.

Ao capturar, **compare viewports** — 1440×900 para o layout, uma altura baixa (620) para forçar a rolagem do diálogo e 390 para o celular. Vários bugs só existem num deles.

Exige a API do Frota360 rodando localmente; ela vive neste mesmo repo: `dotnet run --project src/Api` a partir de `apps/api/` (padrão `https://localhost:7271/api/v1` conforme `.env.development`, sobrescrito por `VITE_API_URL`). Num banco zerado não há usuários — provisione uma empresa pelo backoffice da API (`POST /backoffice/empresa`) e abra o `linkConvite` retornado, que cai em `/convite?token=...`.

## Arquitetura

### Camada de API (`src/api/`)

- `http.ts` — instância única do axios (`http`), com `withCredentials: true`: token e refresh token viajam em cookie `HttpOnly; Secure; SameSite=None` setado pelo servidor, nunca em header `Authorization` nem em storage acessível a JS (mitiga exfiltração por XSS). O interceptor de response: em **401**, tenta exatamente um `/auth/refresh` sem corpo — o refresh token vai no cookie, anexado sozinho pelo navegador — (protegido por um lock de promise em voo, já que a rotação do refresh token invalida o anterior — dois refreshes paralelos quebrariam o segundo), repete a request original uma vez e, em caso de falha, limpa a sessão e redireciona para `/login`. Uma lista fixa de rotas anônimas (`/auth/login`, `/auth/refresh`, `/auth/esqueci-senha`, `/auth/redefinir-senha`, `/convite/consultar`, `/convite/aceitar`) está isenta — um 401 ali significa credencial inválida, não sessão expirada.
- Toda resposta da API vem embrulhada no envelope `{ sucesso, mensagem, dados, erros }`, inclusive as de erro (401/403/422/429). O `unwrap()` em `http.ts` desempacota `dados` e lança `ApiError` (com `erros: string[]`) quando `sucesso` é falso — só ele decide: `dados: null` com sucesso volta como `null`. Os módulos por recurso (`motoristas.ts`, `veiculos.ts`, `rotas.ts`, `manutencoes.ts`, `tiposManutencao.ts`, `usuarios.ts`, `convites.ts`, `auth.ts`) chamam `http` e `unwrap()`.
- `errors.ts` — `mensagensDeErro()` transforma qualquer falha (envelope da API, erro de rede etc.) em `string[]` para exibição pelo componente compartilhado `ErrorList`.
- `types.ts` — o tipo do envelope, `Role` e os DTOs (mantidos em sincronia com a API **à mão**; o `gen:api` só regenera `schema.d.ts`).
- `tokenStorage.ts` — persiste só `frota360.user` (nome/email/papel) no `localStorage`, para a UI. Token e refresh token não passam pelo front: chegam do servidor em cookie `HttpOnly`, e nenhum código aqui os lê ou escreve.
- O multi-tenant é transparente para o front: `empresaId` vem do JWT, o cliente nunca envia id de empresa.

### Autenticação e permissões (`src/auth/`)

- `useSession.ts` expõe o usuário logado de forma reativa via `useSyncExternalStore`, ouvindo o evento nativo `storage` (outras abas) e um evento customizado `frota360:sessao` (mesma aba, já que o `localStorage` não notifica quem escreveu).
- `permissions.ts` (`pode.*`) espelha a matriz de papéis da API (Admin / Supervisor / Operador / Motorista — um motorista é um usuário com essa role, não um cadastro à parte) puramente para esconder ações que dariam 403 — **o servidor é sempre a autoridade de fato**; nunca confie na matriz do cliente para lógica sensível a segurança. ⚠️ `pode.excluir` é **Admin e Supervisor**: exclusão acompanha edição em toda tela de gestão. O que segue exclusivo do Admin são as telas dele — `/usuarios`, `/convites` e `/auditoria`. ⚠️ `pode.editarTiposCombustivel`/`pode.editarPostos` escondem só as **telas** `/tipos-combustivel` e `/postos`: na API a **leitura** desses dois catálogos é aberta a todos os papéis, porque o motorista precisa deles para lançar abastecimento — por isso `AbastecimentosPage` os busca sem `enabled`, ao contrário de `['motoristas']`.
- Os guards de rota vivem em `src/components/RequireAuth.tsx` e são dois: `RequireAuth` (redireciona para `/login` preservando `location.state.from`) e `RequirePode`, que recebe um predicado de `permissions.ts`. Cada rota declara a própria permissão em [src/App.tsx](src/App.tsx) — `<RequirePode permitido={pode.verVeiculos} />`. Guarda por bloco de papéis não serve mais: o motorista enxerga parte do painel.
- **Todo redirecionamento por papel usa `rotaInicial(role)`**, nunca `/dashboard` fixo: o motorista só enxerga `/minhas-rotas`, e mandá-lo ao dashboard faria os guards ficarem em pingue-pongue. Vale também para os destinos pós-login e pós-aceite de convite.
- O papel usado pela UI é cacheado no login/refresh — uma mudança de papel no servidor pode levar até o tempo de vida do token para refletir na interface, mesmo que o servidor já a aplique imediatamente.

### Busca de dados

TanStack Query 5. As cache keys são arrays simples por recurso (`['motoristas']`, `['veiculos']`, `['rotas']`, `['rotas', 'minhas']`, `['rotas', 'resumo', intervalo]`, `['rotas', 'minhas', 'resumo', intervalo]`, `['manutencoes', filtro]`, `['manutencoes', 'resumo']`, `['abastecimentos', 'resumo', recorte]`, `['abastecimentos', filtro]`, `['tiposCombustivel']`, `['tiposCombustivel', 'ativos']`, `['postos']`, `['postos', 'ativos']`, `['auditoria', filtro]`, `['custos', filtro]`, `['custos', 'resumo', recorte]`, `['despesas', filtro]`, `['tiposDespesa']`, `['tiposDespesa', 'ativos']`, `['tiposManutencao']`, `['tiposManutencao', 'ativos']`, `['usuarios']`, `['convites']`), invalidadas após cada mutation na página dona do recurso. `['rotas']` e `['rotas','minhas']` vêm de **endpoints diferentes** e não são pai e filho: invalide a chave exata.

**`['auditoria']` é a única que ninguém invalida, de propósito**: quase toda mutation do app gera uma linha de trilha, e chamar `invalidateQueries(['auditoria'])` de dentro de cada tela faria cada mutation conhecer uma tela que ela não afeta. O `staleTime` de 30 s e o botão "Atualizar" do `PageHeader`, presente em toda tela, resolvem.

**Paginação — toda listagem tem, e o corte é no cliente.** `lib/paginacao.ts` traz o `usePaginacao(itens)`, que recebe a lista **já filtrada e ordenada** e devolve a fatia junto com as props exatas do `Paginacao`:

```tsx
const p = usePaginacao(veiculosFiltrados)
{p.itensDaPagina.map(...)}
<Paginacao {...p} pending={query.isFetching} />
```

O tamanho (10/15/20, padrão 15) é **uma preferência do painel inteiro**, não uma por tela: vive no `localStorage` via `useTamanhoPagina()`. O rodapé some sozinho quando o total cabe na menor opção, e por isso vale ligar em qualquer lista — inclusive nos catálogos curtos.

Três regras ao paginar uma tela:

- ⚠️ **Total de rodapé sai da lista inteira, nunca da página.** `/abastecimentos` e `/despesas` mostram "N lançamentos · Total: R$ X" — virar de página não pode mexer nesses números. Foi o motivo de o corte ser no cliente em vez de no servidor. Em `/abastecimentos` a contagem chega ao componente da tabela como a prop **`quantidade`**, separada das linhas.
- **Nunca chame `resetarPaginacao()` ao filtrar.** O `usePaginacao` **clampa a página no render** (`Math.min(pagina, totalPaginas)`), então uma lista que encolhe nunca deixa a tela vazia. A regra antiga vale só para quem pagina no servidor.
- **Passe a lista depois do filtro.** Paginar antes de filtrar mostraria a página 1 de uma lista que não é a exibida.

**Seis telas paginam no servidor** e usam o outro hook, `usePaginacaoServidor()`: `/abastecimentos`, `/despesas`, `/manutencoes`, `/rotas` (e `/minhas-rotas`), mais `/auditoria` e `/custos`. Nelas o `dados` do envelope é um `ResultadoPaginado<T>` (`itens`/`pagina`/`tamanhoPagina`/`total`/`totalPaginas`), não um array, e o rodapé sai de `paginacao.props(dados)`.

⚠️ **Nessas seis, `resetar()` a cada `onChange` de filtro é obrigatório** — o clamp do cliente não alcança o que o banco recortou, e sem isso filtrar estando na página 4 abre a tela vazia.

⚠️ **O total do rodapé de `/abastecimentos` e `/despesas` vem de `/resumo`, não da lista.** A chave de cache do resumo carrega só o recorte (sem paginação), então virar de página não a invalida — é o que faz "N lançamentos · Total: R$ X" ficar parado enquanto as linhas trocam. Somar `itens` ali seria a regressão que os endpoints vieram evitar.

Atenção à **cross-invalidation**, quando a mutation de um recurso afeta o que outra lista exibe: excluir um veículo também invalida `['rotas']`, porque aquela tabela desnormaliza nome/placa; **salvar ou excluir veículo** invalida `['manutencoes']`, de onde saem o contador do menu e a fila; **excluir uma rota** invalida `['veiculos']`, porque a coluna Situação de `/veiculos` sai de `emRota`; concluir uma manutenção também invalida `['veiculos']`, porque pode avançar o odômetro do veículo. A cadeia mais longa é **rota → veículo → manutenção**: abrir uma rota (quando `kmInicial` supera o odômetro atual) e encerrá-la (`POST /rota/{id}/encerrar`) avançam o odômetro do veículo, que é de onde `atrasada`/`kmRestantes` derivam — então essas mutations invalidam a própria lista, `['veiculos']` **e** `['manutencoes']`. São **três** os caminhos que mexem no odômetro — e o **abastecimento é um deles** desde que passou a registrar a quilometragem: lançar ou corrigir um abastecimento invalida `['abastecimentos']`, `['custos']`, `['veiculos']` **e** `['manutencoes']`. Ao criar um quarto, lembre da cadeia inteira. A segunda cadeia longa é a de **custo**: `['custos']` é alimentada por quatro telas (abastecimento, manutenção, **despesa** e **encerrar rota**, que apura o `kmPercorrido` usado como denominador do R$/km), então encerrar rota invalida **quatro** chaves. Mutação de **tipo de despesa** invalida três (`['tiposDespesa']`, `['despesas']`, `['custos']`): o nome do tipo é desnormalizado na despesa e é a `categoria` da linha de custo. Já **tipo de combustível** e **posto** invalidam só duas (a própria chave e `['abastecimentos']`) — o nome é desnormalizado na listagem, mas a categoria de custo do abastecimento é a constante `"Combustível"`, não o nome do tipo. Ao adicionar uma mutation, consulte o mapa atual em `docs/contexto-web.md` §6.4 antes de assumir que um único `invalidateQueries` basta.

### Estrutura de páginas e componentes compartilhados

As páginas autenticadas são filhas de `RequireAuth` e envolvidas por `AppLayout` ([src/components/AppLayout.tsx](src/components/AppLayout.tsx)), que fornece o menu recolhível (gaveta abaixo de 900px; estado no `localStorage`), o topo com o `SeletorTema` e o "Lançar", e os blocos `PageHeader`/`ErrorList`. Páginas públicas/de autenticação usam `AuthScreen`/`AuthHeading` ([src/components/AuthScreen.tsx](src/components/AuthScreen.tsx)).

As páginas de CRUD (`VeiculosPage`, `RotasPage`, `ManutencoesPage`, `AbastecimentosPage`, `TiposManutencaoPage`, `DespesasPage`, `TiposDespesaPage`, `TiposCombustivelPage`, `PostosPage`, `ConvitesPage`, `MinhasRotasPage`) seguem o mesmo formato — botão "Novo X" no `PageHeader`, tabela paginada, e o cadastro/edição em **modal** — e reaproveitam `src/components/Table.tsx` (`MotoristasPage`, `AuditoriaPage` e `CustosPage` são somente leitura — usam só `TableStates`, e as duas últimas mais o `Paginacao`):

- `TableStates` — renderização compartilhada das linhas de carregando/erro/vazio.
- `RowActions` / `ConfirmDialog` — ícones de editar/excluir por linha e confirmação de ação consequente. Os defaults do `ConfirmDialog` são os da exclusão; `textoConfirmar`/`textoPendente`/`variante` cobrem os outros casos (a troca de permissão em `/usuarios` usa `variante="padrao"`, porque derrubar a sessão de alguém não é destrutivo como apagar um registro).
- `FormDialog` — **todo formulário de criação/edição do painel**, mais as transições de estado que pedem campos ("concluir manutenção", "encerrar rota"). É um `<dialog>` nativo: `showModal()` dá trava de foco, Escape e `::backdrop` de graça, e a tabela continua visível ao fundo. `largura` separa os dois usos — **760** para os cadastros (o `.dialog-grid` cabe em três colunas) e o default **520** para as transições, de dois ou três campos. Não há mais formulário acima da tabela: o antigo `InlineForm` foi removido, e com ele o `window.scrollTo` que a edição fazia.
- `SecaoCampos` — bloco de campos dentro de um `FormDialog`, com título opcional. **Formulário com mais de uns cinco campos agrupa por categoria** ("Dados do posto", "Veículo e motorista", "Vencimento"), em vez de uma fileira sem hierarquia; os diálogos curtos usam uma `SecaoCampos` sem título, que é só o grid. Quem manda na largura de cada campo é o `.dialog-grid` (`auto-fit`/`minmax(190px, 1fr)`) — **não ponha largura fixa no wrapper do campo**; o que precisa da linha inteira (observação, aviso, nota explicativa) recebe a classe `campo-largo`.
- `CampoMoeda` — **todo campo de dinheiro, e só dinheiro**: os dígitos entram pela direita, como no valor do Pix (`589` → `5,89`), com teclado numérico no celular. O estado do formulário guarda o número com ponto (`"5.89"`); a conversão está em `lib/moeda.ts`. ⚠️ **Não use em quantidade**: litros e quilometragem são digitados da esquerda para a direita, em `type="number"` — com a máscara, 48,5 L viraria 0,485.
- `Paginacao` — rodapé com o seletor de itens por página (10/15/20) e o "X–Y de Z" + anterior/próxima. Some quando o total cabe na menor opção — ver a regra completa em **Paginação**, acima.
- `CatalogoSimples` — a tela inteira de um catálogo só com nome + situação: cadastro e edição no mesmo modal, inativar pela linha, excluir com confirmação. `TiposCombustivelPage` e `TiposDespesaPage` são só a configuração dele (API, chave de cache, chaves a invalidar, permissão e textos) — eram cópias quase idênticas, e a duplicação reprovava o quality gate do SonarCloud. `TiposManutencaoPage` (intervalo em km) e `PostosPage` (CNPJ e cidade) têm campos próprios e continuam à parte.
- `PainelDialog` — o diálogo que só mostra conteúdo, com "Fechar" como única ação. É o irmão do `ConfirmDialog` (confirma) e do `FormDialog` (submete): serve detalhe sob demanda, como os lançamentos de um veículo em `/custos`.
- `TrajetoRota` / `CampoEndereco` / `MapaRota` — o bloco "Trajeto" do formulário de rota, compartilhado por `/rotas` e `/minhas-rotas`: autocomplete do **Places API (New)**, mapa com traçado e marcadores, e o resumo de distância/duração. **Leia [docs/contexto-web.md §8.3](../../docs/contexto-web.md) antes de mexer** — as decisões não são óbvias: o `PlaceAutocompleteElement` é Web Component (o widget legado quebraria dentro do `<dialog>`), o `APIProvider` fica no componente e não na raiz, e a chave de cache `['rota','calculo',…]` existe porque **cada cálculo é cobrado pela Google**. ⚠️ Três armadilhas ali só apareceram na verificação com Playwright, e nenhuma quebra `tsc -b` nem `oxlint`: o evento entrega `placePrediction` e não `place`; o shadow root é fechado e a caixa do campo tem de ser desenhada no host; e a economia de custo depende de a query ficar desabilitada quando já existe traçado salvo. ⚠️ Nada ali pode bloquear o salvamento: endereço é obrigatório na API, coordenada e traçado não são.
- `components/Blocos.tsx` — as peças do design: `Bloco` (título + ação + cards), `FiltroPilulas` (filtro com contagem), `ColunaDoResumo`, `IdentidadeDoVeiculo` (nome + placa), `QuantoFalta` (barra de manutenção), `BarraDeComposicao` e `RankingDeCusto`. **Tela nova se monta com elas**, não com `div` estilizada.
- `PainelCustoMensal` — custo dos últimos 6 meses, no dashboard e em `/custos`: resumo do mês selecionado + colunas empilhadas feitas com divs (`--grafico-1/2/3`, `SERIES_CUSTO` em `lib/custo.ts`), com tooltip por fatia. ⚠️ A média considera **só os meses fechados**. Ver `docs/contexto-web.md` §5.1.
- `useFilaDeManutencao` (`lib/filaDeManutencao.ts`) — as pendentes da mais urgente para a menos, com as contagens; usada em dashboard, `/manutencoes` e `/veiculos`. ⚠️ `GET /manutencao` ordena por km previsto, que **não é urgência**: nunca corte aquela lista na ordem em que chega.
- `BotaoExportar` + `useExportacao` — exportar o recorte da tela para `.xlsx`; o download e a leitura do erro ficam em `api/planilha.ts`.
- `OpcoesDeVeiculo` / `veiculosParaLancar` — select de veículo: o primeiro para **filtros** (inativos num grupo no fim), o segundo para **formulários** (só ativos, mais o do registro em edição).
- `useAcaoDeNavegacao` (`lib/acaoDeNavegacao.ts`) — abre na tela de destino o diálogo pedido por outra ("Lançar" do topo, "Concluir" do dashboard), por `location.state`, limpo assim que lido.
- `FiltroPeriodo` — o filtro de data do sistema: períodos prontos (`Hoje`, `Últimos 7/30 dias`, `Este mês`, `Mês passado`, `Últimos 3/6 meses`, `Este ano`, `Ano passado`) e, por último, `Personalizado…` com De/Até, que só aplica o intervalo quando ele é válido. Usado por `/manutencoes`, `/abastecimentos`, `/despesas`, `/custos` e `/auditoria`; o estado da tela é um `FiltroDePeriodo`, convertido por `intervaloDoFiltro`. **Filtro de data novo usa este componente**, não dois campos `date` soltos; a conversão para `de`/`ate` vive em `lib/periodo.ts` e acontece no cliente — a API só conhece intervalo. O mesmo arquivo tem os intervalos fixos do dashboard: `mesAteHoje`, `mesmoPeriodoDoMesPassado` e `ultimosMeses(n)`.

A visibilidade dos botões de novo/editar/excluir é controlada por `pode.*` de `auth/permissions.ts`, não escondendo a página inteira. É assim que `/veiculos` e `/manutencoes` ficam read-only para o motorista sem código condicional novo.

### Design system

Adotado em 22/12/2026 ([ADR-013](../../wiki/ADR-013-Novo-design-system.md)); tokens e classes em `src/styles/design-system.css`, para painel, telas de acesso e landing.

- **Camadas**: fundo cinza → painel branco (raio 26) → `.bloco` cinza-claro (22) → `.card` branco (18, borda de 1px). Sombra só em diálogo e menu. Raio vem de `--radius-*`, nunca solto.
- **Fonte**: Instrument Sans; IBM Plex Mono só em placa (`.placa`). Nada abaixo de 13px nem em caixa alta.
- **`.btn-primary` é preto** (`--color-acao`), não azul. Texto secundário é sempre `--color-text-muted`.
- **Nenhum hex em `.tsx`.** Todo token tem valor nos dois modos: cor crua quebra no escuro sem quebrar teste nenhum.
- **Modo escuro** = `data-tema='escuro'` no `<html>` (`lib/tema.ts`, chave `frota360.tema`; um script no `<head>` do `index.html` aplica antes da primeira pintura). Padrão claro. ⚠️ **Não use `prefers-color-scheme`**: quem decide é a escolha no app, não o sistema. Cor fora do CSS (Google Maps) sai de `getComputedStyle` + `useTema()`.
- **Tabela larga rola dentro de `.card-rolavel`**, nunca a página. Mudou tela, confira nos dois modos, em 1440 e em 390.
- **Impressão** só existe no dossiê do veículo: `.nao-imprimir` some no papel, e os tokens do escuro ficam em `@media screen` para o PDF sair sempre claro.

O diálogo tem quatro classes próprias além de `.dialog`/`.dialog-title`/`.dialog-body`/`.dialog-actions`: `.dialog-corpo` é o **único trecho rolável** (o `.dialog` para em `85vh`, e título e ações ficam fixos); `.dialog-secao-titulo` é o cabeçalho de cada `SecaoCampos`; `.dialog-grid` é o grid `auto-fit`/`minmax(190px, 1fr)` que decide a largura dos campos — três colunas no modal de 760px, uma no celular, sem media query; e `.campo-largo` é o `grid-column: 1 / -1` de quem precisa da linha inteira.

⚠️ **Não tire o `inset: 0` + `margin: auto` do `.dialog`.** É o par que centra um `<dialog>` modal, e ele vem da folha do navegador — mas o **preflight do Tailwind v4 zera `margin` em `*`**, `<dialog>` incluído. Sem essas duas linhas todo diálogo do app cola no canto superior esquerdo. Pelo mesmo motivo o `useAbrirModalAoMontar` reposiciona o foco: com o corpo rolando, o Chrome torna o contêiner de rolagem focável e o `showModal()` pousa o foco nele, deixando o anel de foco em volta do formulário inteiro. O hook só intervém nesse caso — `autoFocus` declarado continua tendo a palavra final.

**Cor de situação — leia a tabela normativa em [docs/contexto-web.md §8.1](../../docs/contexto-web.md) antes de colorir qualquer estado novo.** Em resumo:

- **Situação se sinaliza pela classe `.tag`, nunca por `style` inline.** A `.tag` é uma pílula de fundo tonal com o texto na cor do estado, sem barra lateral e sem caixa alta.
- São **cinco** tokens de estado em `:root`, cada um com seu `-bg`: `--color-accent` (acontecendo agora), `--color-success` (concluído/saudável), `--color-warning` (atenção em breve), `--color-danger` (falha/destrutivo) e a rampa neutra (sem estado). **Não invente um hex novo nem um sexto tom.**
- A cor diz a **consequência, não a entidade**: um tom por entidade transforma a tabela em arco-íris. Cinza é ausência de estado, não "qualquer coisa que terminou"; azul é reservado ao que está em curso, nunca ênfase decorativa num dado que não é situação.
- Quando a cor precisar aparecer fora de uma tag (texto de andamento, borda de alerta), use os mesmos `var(--color-*)`, na mesma escala da tag daquela linha.
- Os helpers que decidem rótulo e classe vivem em `lib/`, não dentro da página: `lib/rota.ts` (`statusDaRota`) e `lib/manutencao.ts` (`badgeDaManutencao`, `estaVencendo`, `ordenarPorUrgencia`, `FAIXA_AVISO`, `FAIXA_AVISO_DIAS`).

A `LandingPage` ([src/pages/LandingPage.tsx](src/pages/LandingPage.tsx)) usa a **mesma linguagem do painel**, nos dois modos; `src/styles/landing.css`, escopada em `.lp`, guarda só o hero, a demonstração e o ritmo das seções. Ao editá-la:

- **Só prometa o que existe**: não há rastreamento por GPS nem depoimento autorizado.
- A **matriz de permissões** espelha a da API — mudou papel, mude ali (excluir é Admin e Supervisor).
- Área rolável passa pelo componente `Rolagem`, para ser alcançável pelo teclado.
- Os números são ilustrativos. Detalhes em [docs/contexto-web.md §3.1](../../docs/contexto-web.md).

### Roteamento

`BrowserRouter` único em [src/App.tsx](src/App.tsx); rotas desconhecidas redirecionam para `/`. Rota autenticada nova entra dentro do wrapper `RequireAuth`, aninhada num `<RequirePode permitido={pode.X} />` com o predicado da própria tela, e precisa ser adicionada também ao menu em `AppLayout.tsx` e à matriz em `auth/permissions.ts`.

O menu tem **quatro** categorias para a gestão — **Operação** (visão geral, manutenções, veículos, rotas, motoristas), **Financeiro** (custos, abastecimentos, despesas), **Parametrização** (os catálogos, Admin/Supervisor) e **Controle** (Admin: usuários, convites, auditoria) —, e duas para o motorista (**Operação** e **Visualização**). Tela de catálogo nova entra em `PARAMETRIZACAO`. "Manutenções" leva um contador de atrasadas + vencendo.

**Não há guarda por bloco de papéis** (os antigos `RequireGestao`/`RequireGestor`/`RequireAdmin`/`RequireMotorista` não existem mais): desde que o motorista passou a enxergar parte do painel, quem manda é a tela, não o papel. Por isso as entradas `pode.ver*` são **por tela** — um booleano único de "é gestão" seria mentira.

### Google Maps

`@vis.gl/react-google-maps` (+ `@types/google.maps`, que é dependência **direta** de propósito: veio transitiva e sumiria numa atualização da biblioteca). O `tsconfig.app.json` restringe `types`, então `"google.maps"` precisa estar listado ali — sem isso o `tsc -b` não acha o namespace `google`.

Três bibliotecas do Maps são carregadas (`places`, `marker`, `geometry`). A `geometry` está lá pelo `encoding.decodePath`, que decodifica a polyline **sem dependência extra** — não instale um decodificador de polyline.

### Configuração de ambiente

São duas as variáveis de ambiente, ambas embutidas no bundle em tempo de build:

- `VITE_API_URL` — definida por ambiente em `.env.development`/`.env.production` (a de produção aponta para `https://api.frota360app.com.br/api/v1`).
- `VITE_GOOGLE_MAPS_KEY` — chave de browser do Maps JavaScript API + Places API (New). Em dev vive em `.env.local`, que é gitignored (modelo em `.env.example`); no deploy vem da variável de mesmo nome do environment `production` do GitHub.

⚠️ **`VITE_` não é segredo.** O Vite substitui a variável no código em tempo de build, então o valor fica legível no bundle servido a qualquer visitante. A única proteção possível é a restrição por referenciador HTTP no Google Cloud Console. Chave que precisa ficar secreta — como a da **Routes API** — mora no backend (`GoogleRoutes:ApiKey`) e nunca ganha um par `VITE_`.
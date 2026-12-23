# Plano de redesign do Frota360

> Data: 22/12/2026. Base analisada: commit `bfa71d6` (#31).
> Escopo: só front (`apps/web`). Nenhum endpoint, DTO, regra de negócio ou permissão muda.
> **Situação: implementado em 22/12/2026, em uma PR única** (branch `feat/redesign`), por decisão de Paulo. As etapas da §5 eram seis PRs; os IDs continuam valendo como referência. O que mudou em relação ao plano original está na §8.

## 1. O que existe nesta pasta

| Caminho | Para que serve |
|---|---|
| `telas/*.png` e `referencia/*.html` | As referências visuais. Removidas no fim da implementação (DES-18). |
| `tokens.css` | As cores e os raios. Removido no fim: os valores vivem em `apps/web/src/styles/design-system.css`. |
| `logo/` | Logo, símbolo, favicon e ícone. O texto já está em curvas, então não depende de fonte. |

Os HTML são referência de aparência, **não código para copiar**: usam estilo inline e dados fictícios. As variáveis deles têm nomes próprios; a equivalência está na §3.

## 2. Regras que valem para todas as tarefas

1. **Se o desenho e o comportamento atual divergirem, vale o comportamento atual**, salvo o que está listado na §4. Os dados do desenho são inventados.
2. **Os 782 testes são a rede de segurança.** Teste só muda quando o texto ou a estrutura mudou de propósito, e a mudança precisa ser citada no resumo da tarefa. Nunca apagar uma verificação de regra de negócio.
3. Permissões continuam em `pode.*`. Botão que o papel não pode usar some, como hoje.
4. Cor, raio e fonte vêm dos tokens. Nenhum hex novo em `.tsx`.
5. Situação continua em `.tag`, com os cinco significados de `docs/contexto-web.md` §8.1. Muda a forma, não o significado.
6. Todo merge na `main` vai para produção. Por isso a PR só entra completa: pela metade, ficariam dois visuais misturados.
7. Não commitar sem pedido explícito (`CLAUDE.md` da raiz).
8. A cada PR, atualizar `docs/contexto-web.md` e `apps/web/CLAUDE.md`, e `wiki/Telas.md` quando a tela mudar.

## 3. Linguagem visual

**Camadas:** fundo cinza (`--color-fundo`) → painel branco raio 26 → bloco cinza-claro raio 22 com 6px de respiro → card branco raio 18 com borda de 1px. Sem sombra, exceto em diálogo e menu.

| Elemento | Medida |
|---|---|
| Fonte | Instrument Sans em tudo; IBM Plex Mono só em placa e odômetro |
| Título da página | 27px, peso 600 |
| Título de card | 18px, peso 600 |
| Número de destaque | 34 a 38px, peso 600 |
| Corpo | 15px. Nenhum texto abaixo de 13px |
| Botão principal | preto (`--color-acao`), pílula, 46px de altura |
| Botão secundário | contorno `--color-contorno-suave`, pílula |
| Campo | 46px, raio 14, contorno `--color-contorno`, texto 16px |
| Filtro por situação | pílulas agrupadas; a ativa fica preta |
| `.tag` | pílula, fundo tonal, sem barra lateral e sem caixa alta |
| Cabeçalho de tabela | texto normal, 14px, `--color-text-muted`, sem caixa alta |
| Área de toque | 44px nas ações principais |

**Equivalência das variáveis dos HTML de referência:**

| No HTML | No código | No HTML | No código |
|---|---|---|---|
| `--fundo` | `--color-fundo` | `--azul` | `--color-accent` |
| `--painel` | `--color-bg` | `--link` | `--color-link` |
| `--bloco` | `--color-surface` | `--g1` `--g2` `--g3` | `--grafico-1` a `-3` |
| `--card` | `--color-card` | `--vermelho-t` / `--vermelho` | `--color-danger` / `-barra` |
| `--borda` / `--linha` | `--color-divider` / `--color-linha` | `--ambar-t` / `--ambar` | `--color-warning` / `-barra` |
| `--contorno` / `--contorno2` | `--color-contorno` / `-suave` | `--aviso` / `--aviso-t` | `--color-warning-bg` / `-aviso` |
| `--tinta` / `2` / `3` | `--color-text` / `-2` / `-muted` | `--pill-azul` / `-t` | `--color-accent-100` / `-700` |
| `--acao` / `--acao-t` | `--color-acao` / `-texto` | `--pill-verde` / `-t` | `--color-success-bg` / `--color-success` |
| `--trilho` / `--sel` | `--color-trilho` / `--color-selecao` | `--erro-b` | `--color-danger-bg` |
| `--emdia` / `--detalhe` | `--color-emdia` / `--color-detalhe` | `--verde-t` | `--color-success-texto` |
| `--logo` / `--bloco2` | `--color-marca-bloco` / `--color-trilho` | `--hero` / `--hero2` | `--color-hero` / `-texto-2` |

## 4. Onde o desenho não bate com o sistema

Decisões padrão. Se Paulo decidir diferente, altere aqui antes de começar a tarefa.

| # | No desenho | O que fazer |
|---|---|---|
| D1 | Topo com busca, "Toda a frota" e "+ Lançar" | Busca e seletor **ficam de fora**: não há função por trás. "+ Lançar" é um menu que **abre o formulário direto** na tela de destino, por `location.state`, conforme `pode.*`. O Motorista não tem o botão: só restaria Abastecimentos, que já está no menu dele. |
| D2 | Não aparece o botão Sair nem o perfil | O bloco do usuário, no rodapé do menu, leva a `/perfil` e tem o botão Sair ao lado, com `aria-label="Sair"`. |
| D3 | "Novo veículo" como formulário fixo na tela | Manter no `FormDialog`, como todo cadastro. Usar o estilo dos campos do desenho. |
| D4 | O dashboard não tem mais a lista "Precisa de atenção" | Manutenção vira o card principal. Rota esquecida vai para o **topo** de "Rotas em andamento", com tag: o servidor manda a mais recente primeiro, e ela sumiria no corte de 5. "Veículo sem abastecimento" vira aviso em `/custos`, onde "manutenção sem custo" já aparece. **Nenhum alerta pode sumir do sistema.** |
| D5 | Data "1–22 dez." com seta no dashboard | Texto simples, sem seletor. O dashboard continua sempre no mês atual. |
| D6 | "Esqueci minha senha" na mesma tela do login | Manter a rota `/esqueci-senha`. |
| D7 | Depoimento de cliente na landing | **Não publicar o bloco** enquanto não houver depoimento real e autorizado. |
| D8 | Landing promete "em uma semana" e "20 minutos" | A landing anterior **já publicava** as duas, então foram mantidas. Paulo confirma antes do merge. |
| D9 | Filtro de período reduzido em Custos | Manter o `FiltroPeriodo` completo, inclusive "Personalizado…". |
| D10 | Não há desenho das outras telas nem do menu no celular | Outras telas recebem o visual pelos componentes comuns. No celular (abaixo de 900px), o menu vira gaveta aberta por um botão no topo; fecha com Escape e ao navegar, e devolve o foco. |

## 5. Tarefas

Tamanho: P, M ou G. Todas são `[FRONTEND]`.

### Etapa 1: Fundação (todas as telas mudam juntas)

| ID | Tarefa | Tam. | Depende |
|---|---|---|---|
| DES-01 | Tokens em `design-system.css` | M | |
| DES-02 | Fontes em `index.html` | P | |
| DES-03 | Logo, favicon e ícone | P | |
| DES-04 | Classes e componentes comuns | G | 01 |
| DES-05 | `AppLayout`: menu e topo | G | 03, 04 |
| DES-06 | Limpeza das 22 páginas e componentes | M | 04 |
| DES-07 | Documentação e ADR-013 | P | 06 |

**DES-01.** Trocar o bloco `:root` por `tokens.css`, com o bloco escuro incluído, mas sem nada que ligue `data-tema`. O `body` passa a usar `--color-fundo`. O `.dialog::backdrop` passa a usar `--color-veu`.

**DES-02.** Trocar Archivo por Instrument Sans (400, 500, 600) e IBM Plex Mono (400).

**DES-03.** Reescrever `components/Logo.tsx` com os caminhos de `logo/`. Manter os nomes `LogoMark` e `Wordmark`, e atualizar os três usos (`AppLayout`, `LoginPage`, `LandingPage`). Copiar `favicon.svg` e `apple-touch-icon.png` para `public/` e adicionar o `<link rel="apple-touch-icon">`. O favicon atual ainda é o do Vite.

**DES-04.** Atualizar `.btn*`, `.input`, `.field`, `.tag*`, `.table` e `.dialog*`, mais `components/Table.tsx`. Criar `.bloco`, `.card` e `.filtro-pilulas`. Cuidados:
- `.btn-primary` usa `--color-acao` e `--color-acao-texto`, não mais o acento.
- Manter `inset: 0` + `margin: auto` no `.dialog`, e `.dialog-corpo` como único trecho rolável.
- `.input-underline` deixa de existir com o novo login (DES-14). Até lá, continua funcionando.
- `.campo-endereco` tem `border-radius: 0` fixo no host e nos `::part()`. A lista de sugestões continua usando `box-shadow` no lugar de borda.

**DES-05.** Menu nas categorias abaixo, com abrir e fechar por categoria e recolher o menu inteiro (preferência já existente):

| Categoria | Itens |
|---|---|
| Operação | Visão geral, Manutenções, Veículos, Rotas, Motoristas |
| Financeiro | Custos, Abastecimentos, Despesas |
| Parametrização | Tipos de manutenção, de despesa e de combustível, Postos |
| Controle | Usuários, Convites, Auditoria |

- O papel Motorista mantém os itens e as categorias que tem hoje.
- "Manutenções" mostra um contador com `atrasadas + vencendo`, da chave `['manutencoes','resumo']`. A consulta só roda para a gestão: o endpoint responde 403 ao Motorista.
- Incluir `/manutencao/resumo` nos handlers padrão de `test/servidor.ts`: request sem handler reprova o teste, e o menu está em todas as telas.
- Editar e excluir veículo passam a invalidar `['manutencoes']`, senão o contador fica velho.
- O nome da empresa fica abaixo de "Frota 360", com o nome inteiro no `title`.
- Atualizar o texto do `CLAUDE.md` que descreve as três categorias atuais.

**DES-06.** Em todas as páginas:
- Trocar o `mutedText` (`color-mix(... 55%, transparent)`, em 21 arquivos, mais `.text-muted` e `.trajeto-nota`, com variantes de 60, 65 e 70%) por `var(--color-text-muted)`. O valor atual dá contraste 3,96 sobre branco, abaixo do mínimo de 4,5.
- Levar a pelo menos 13px os cerca de 54 textos menores e tirar o `uppercase` das 13 linhas que o usam.
- Trocar as bordas soltas (`2px` e `1px`) por blocos e cards, e remover `borderRadius` e fundos soltos.
- Conferir os usos de `--color-accent-300`, `-400` e `-800`, que mudaram de tom.

**DES-07.** Reescrever a seção "Design system" de `apps/web/CLAUDE.md` e a §8 de `docs/contexto-web.md`. **É obrigatório neste PR:** hoje elas mandam usar raio 0, Archivo e barra lateral na tag, e fariam as próximas sessões desfazer o redesign. Criar `wiki/ADR-013-Novo-design-system.md` e a linha em `Decisoes-de-Arquitetura.md`.

**Pronto quando:** todas as rotas abrem no visual novo em 1440 e 390px, para os papéis Admin e Motorista, **e as telas públicas**, que usam os mesmos tokens e classes, sem rolagem horizontal da página.

### Etapa 2: Visão geral

| ID | Tarefa | Tam. | Depende |
|---|---|---|---|
| DES-08 | Resumo e card "Manutenção da frota" | G | Etapa 1 |
| DES-09 | `PainelCustoMensal`, ranking e rotas em andamento | M | Etapa 1 |

Referência: `telas/dashboard.png`.

**DES-08.** De onde vem cada dado:

| No desenho | Origem |
|---|---|
| Custo do mês e variação | `custosApi.resumo`, já consultado hoje |
| Frota agora, rotas encerradas, km | `veiculos`, `rotasApi.resumo` |
| Atrasadas e vencendo | `manutencoesApi.resumo` |
| Em dia | `total` de `GET /manutencao?status=Pendente` − atrasadas − vencendo |
| Linhas da tabela (5) | a mesma lista de pendentes, `tamanhoPagina: 100`, **ordenada no cliente** (atrasada primeiro, depois menor `kmRestantes`). O servidor ordena por km previsto, que não é urgência |
| Aviso "Vai vencer no meio da rota" | rota ativa com `dataCalculoRota` cujo veículo tem pendência com `kmRestantes` entre 0 e `distanciaMetros / 1000`. Sem caso, o aviso não aparece |

- **Barra "Quanto falta":** criar `progressoDaManutencao` em `lib/manutencao.ts`, com teste: `1 − kmRestantes / intervaloKm`, limitado entre 3% e 100%. O `intervaloKm` vem do tipo; sem ele, ou para o Motorista (que não lê os tipos), usar 10.000. Atrasada é sempre 100%. Vencida só pela data tem `kmRestantes` positivo: o texto é "prazo venceu em…" (`detalheDaManutencao`), nunca "faltam N km".
- "Concluir" e "Replanejar" levam a `/manutencoes` com o diálogo da linha já aberto, via `location.state`. Só aparecem com `pode.editarManutencoes`.
- Os quatro filtros agem sobre a lista já carregada.

**DES-09.** Manter o componente e a lógica de comparação. Mudar as cores em `SERIES_CUSTO` para `--grafico-*`. **Mudança de regra visual:** a linha de média passa a considerar só os meses fechados; hoje inclui o mês em andamento, que puxa a média para baixo. Ajustar os testes.

### Etapa 3: Manutenções e Veículos

| ID | Tarefa | Tam. | Depende |
|---|---|---|---|
| DES-10 | Manutenções: resumo, fila e histórico | G | DES-08 |
| DES-11 | Manutenções: custo por mês e por veículo | M | DES-09 |
| DES-12 | Veículos: filtros e coluna "Próxima manutenção" | M | DES-08 |

Referências: `telas/manutencoes*.png`, `telas/veiculos.png`.

**DES-10.**
- Fila = `status=Pendente`; Histórico = `status=Realizada`. O Histórico mantém `usePaginacaoServidor`, o filtro de período e `resetar()` a cada filtro.
- Atrasadas, Vencendo e Em dia não existem como filtro na API. Separar no cliente sobre os pendentes (`tamanhoPagina: 100`). Se `total` passar de 100, mesclar os `urgentes` de `/manutencao/resumo` (até 10, já na ordem certa) e avisar que a lista é parcial. Não criar endpoint agora.
- Excluir aparece com `pode.excluir` (Admin e Supervisor).
- Motorista: sem custo, sem ações e sem o bloco de custo.

**DES-11.** `custosApi.resumo({ origem: 'Manutencao', ...ultimosMeses(6) })`: `porMes` alimenta as barras, e uma consulta do mês atual com a mesma origem alimenta o ranking por `porVeiculo`. Só com `pode.verCustos`.

**DES-12.** Para cada veículo, a pendência mais urgente vem da lista de pendentes: atrasada primeiro, depois a de menor `kmRestantes`. Sem pendência, mostrar "Nada agendado". A edição continua reenviando `ultimoMotorista` e `dataUltimaViagem`.

### Etapa 4: Custos

| ID | Tarefa | Tam. | Depende |
|---|---|---|---|
| DES-13 | Filtros, resumo, gráfico e tabela | G | DES-09 |

Referências: `telas/custos.png`, `telas/custos-lancamentos.png`.

- O gráfico volta para `/custos`, reaproveitando `PainelCustoMensal`. Consulta própria: `custosApi.resumo({ veiculoId, motoristaId, origem, ...ultimosMeses(6) })`. O **período não afeta o gráfico**, só o resumo e a tabela.
- Variação do resumo: mostrar só quando houver período anterior equivalente ("Este mês" e "Mês passado"). Nos demais, mostrar o número de lançamentos.
- Os 6 indicadores continuam, agrupados em três colunas. Manter a origem de cada km: rotas encerradas no R$/km e odômetro no consumo.
- Manter os dois avisos do filtro por motorista e o de manutenção sem custo. Acrescentar o de veículo que rodou sem abastecimento (D4), só sem filtro de motorista e de origem.
- O nome do veículo abre o `PainelDialog` de lançamentos, no lugar do botão "Ver". Precisa ser um `<button>` com nome acessível.
- Atualizar o trecho do `CLAUDE.md` que diz que `/custos` não tem gráfico.

### Etapa 5: Login e landing

| ID | Tarefa | Tam. | Depende |
|---|---|---|---|
| DES-14 | `AuthScreen` e as cinco telas de acesso | M | Etapa 1 |
| DES-15 | Landing | G | Etapa 1 |

Referências: `telas/login*.png`, `telas/landing*.png`.

**DES-14.** Login, esqueci a senha, redefinir senha, aceitar convite e link inválido usam a mesma casca, com o caminhão no painel azul. A mensagem de erro continua sendo a da API, literal.

**DES-15.**
- Manter o formulário por `mailto:` com a confirmação que não afirma que o e-mail abriu, as áreas roláveis acessíveis pelo teclado, o "Sim"/"Não" em texto e `prefers-reduced-motion`.
- Reescrever `landing.css`; tirar o que não for mais usado.
- **Corrigir a matriz de permissões:** a landing atual diz que só o Admin exclui, mas a API também permite ao Supervisor. A lista correta está no desenho, que também inclui o Motorista.
- Aplicar D7 e D8 antes do merge.

### Etapa 6: Modo escuro

| ID | Tarefa | Tam. | Depende |
|---|---|---|---|
| DES-16 | Google Maps no escuro | M | Etapa 1 |
| DES-17 | `useTema` e botão claro/escuro | M | Etapas 2 a 5 |
| DES-18 | Revisão final e capturas novas | M | 16, 17 |

**DES-16.** `.campo-endereco` declara `color-scheme: light` de propósito: sem isso, o widget usava o tema do sistema e o texto sumia. Trocar por um valor que siga o tema do app, não o do sistema. Em `MapaRota.tsx`, há sete cores fixas em hex: ler dos tokens com `getComputedStyle`, porque o Maps não aceita `var()`.

**DES-17.** `data-tema` no `<html>`, guardado em `frota360.tema` por `lib/preferencias.ts`. Padrão: claro. Aplicar o tema com um script curto no `<head>`, antes da primeira pintura, para não piscar. O botão aparece no topo do painel, no login e na landing.

**DES-18.** Percorrer todas as rotas nos dois modos. Refazer as capturas de `docs/img/rfc/` e atualizar o RFC e `wiki/Telas.md`. Remover `docs/redesign/telas/` e `referencia/` (6 MB), que já cumpriram o papel.

## 6. Verificação

1. `npm run lint`, `npm run build` e `npm run test:cov`, em `apps/web`.
2. Com o Playwright MCP, em 1440×900, 1440×620 e 390×844: comparar com o PNG de `telas/`.
3. Testar com Admin, Operador e Motorista. O Operador vê o dashboard, mas não conclui manutenção.
4. Testar o vazio, o carregando e o erro de cada bloco novo. O desenho só mostra o caminho cheio.
5. Navegar só com o teclado pelo menu, pelos filtros e pelos diálogos.

## 7. Pendências para Paulo

- **D7**: depoimento real e autorizado, se quiser o bloco na landing.
- **D8**: confirmar "uma semana" e "20 minutos".

## 8. O que a implementação decidiu além do plano

| Decisão | Motivo |
|---|---|
| Período só no Histórico de `/manutencoes` | Pendência agendada só por km não tem data e sumiria da fila |
| Fila de manutenção paginada no cliente | Até 100 linhas de uma vez deixavam o bloco de custo inalcançável |
| "Atualizar", "Cadastrado em" e excluir em Veículos mantidos | O desenho os omite sem dizer por quê (regra 1 da §2) |
| "Litros considerados" no lugar de "litros abastecidos" | A API desconta o primeiro abastecimento de cada veículo |
| "Observação" deixou de ser coluna em `/abastecimentos` | A tabela não cabia em 1440px; o texto fica sob o valor |
| Categorias abertas do menu guardadas no `localStorage` | O `AppLayout` é montado de novo em cada página |
| Textos da landing: "Ver custos e rotas de toda a frota" e "Saiba quem está na rua" | O Motorista também vê os veículos, e o sistema não rastreia posição |
| Coluna do Motorista e linha "Lançar abastecimentos" na matriz de permissões | Conferida contra a API |

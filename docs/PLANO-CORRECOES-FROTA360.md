# Plano de correções e melhorias do Frota360

> Data: 22/12/2026. Base analisada: commit `bfa71d6` (#31).
> Origem: os defeitos vêm da leitura do código; as melhorias, da pesquisa de concorrentes e das dores do nosso primeiro cliente.

| Parte | O que é | Itens | Detalhe |
|---|---|---|---|
| 1. Defeitos | O sistema já faz, mas faz errado | COR-01 a COR-03 | ✅ Feitos em 23/12/2026; falta o merge |
| 2. Melhorias | O sistema ainda não faz | MEL-01 a MEL-18 | ✅ MEL-01 a MEL-07 feitas em 23/12/2026 e MEL-08 e MEL-09 em 29/12/2026; as demais, detalhar antes de codar |
| 3. Diferenciais e indicadores | O que não vimos nos concorrentes, e números para decidir | DIF-01 a DIF-06, IND-01 a IND-05 | ✅ DIF-01 a DIF-04 e IND-01 a IND-05 feitas em 29/12/2026; as demais, detalhar antes de codar |

**Marcar como feito:** depois que uma melhoria, um diferencial ou um indicador for feito e testado, marque-o como ✅ Feito neste documento: na tabela da parte e no título do item, com a data.

**Ordem geral:** primeiro os defeitos, depois as melhorias. DIF-01 e IND-01 podem entrar já no piloto. O backup do banco não está neste plano, mas precisa existir antes de entrar dado real do nosso primeiro cliente.

---

# Parte 1: defeitos

Nenhum foi reproduzido com o sistema rodando, por isso cada correção começa por um teste que falha.

| ID | Problema | Camadas | Tamanho | Migration | Situação |
|---|---|---|---|---|---|
| COR-01 | Limite de login é compartilhado por todos os clientes | API, front | P | Não | ✅ Feito |
| COR-02 | Veículo ou motorista pode ter duas rotas abertas | API, front | M | Sim | ✅ Feito |
| COR-03 | Manutenção concluída não pode ser corrigida | API, front | M | Não | ✅ Feito |

As três são independentes. Ordem sugerida: COR-01, COR-02, COR-03, um PR para cada.

**Regras gerais**

- Teste primeiro, depois a correção.
- Merge na `main` vai para produção.
- Não commitar sem pedido explícito.
- Atualizar a documentação no mesmo PR.

**Conflito com o redesign:** a COR-03 mexe em `ManutencoesPage.tsx`, que a DES-10 vai refazer. Faça a COR-03 antes dela ou inclua a ação nova na DES-10.

---

## COR-01: limite de login por IP

> ✅ **Feito em 23/12/2026**, na branch `fix/limite-login-e-rota-unica`. Falta o merge. O limite ficou em 10/min no login e 30/min no refresh, por IP.

### Problema

Em `apps/api/src/Api/Program.cs`, a política `auth` usa `options.AddFixedWindowLimiter("auth", ...)`. Essa forma cria **um único contador para o sistema inteiro**. O limite global, logo acima, já separa por IP.

Dividem as mesmas 5 chamadas por minuto, somando todas as empresas:

- `/auth/login`, `/auth/refresh`, `/auth/esqueci-senha`, `/auth/redefinir-senha`, `/auth/alterar-senha`
- `/convite/consultar`, `/convite/aceitar`
- `/backoffice/empresa`

### Efeito

- A sexta chamada no mesmo minuto recebe 429, de qualquer cliente.
- Qualquer pessoa trava a entrada de todos com 5 requisições por minuto.
- Em `apps/web/src/api/http.ts`, qualquer falha no refresh limpa a sessão e manda para `/login`. Um 429 ali derruba quem estava trabalhando.

### Correção

**[BACKEND]** Trocar a política por uma com partição por IP:

```csharp
options.AddPolicy("auth", context =>
    RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
```

**[BACKEND]** Tirar o `/auth/refresh` dessa política e criar uma `refresh`, também por IP, com limite maior (sugestão: 30/min). Num escritório, todos saem pelo mesmo IP: com 5/min, a equipe de um cliente ainda se bloquearia sozinha.

**[FRONTEND]** Em `http.ts`, não encerrar a sessão quando o refresh falhar com 429. Só mostrar o erro.

### Decisão pendente

- [x] O login fica em 5/min por IP? Pode ser pouco quando a equipe inteira entra no mesmo horário, pelo mesmo motivo acima. **Decidido: 10/min.**

### Testes

- [x] Dois IPs diferentes: esgotar o limite de um não afeta o outro.
- [x] Mesmo IP: a chamada acima do limite recebe 429 no envelope `ApiResponse`.
- [x] `/auth/refresh` não consome o limite do login.
- [x] Front: refresh com 429 não limpa a sessão; refresh com 401 continua limpando.

Os limites vivem hoje dentro do `Program.cs`, que nenhuma suíte alcança. Para testar, extraia a configuração para uma classe própria, como já foi feito com `Observabilidade.cs`.

### Documentação

`docs/contexto-api.md`, `apps/api/README.md`, `wiki/Referencia-da-API.md`, `wiki/Seguranca-e-LGPD.md` e a RNF07 em `wiki/Requisitos.md` e no RFC. A wiki já promete limite por IP; ajuste os números se eles mudarem.

---

## COR-02: uma rota aberta por veículo e por motorista

> ✅ **Feito em 23/12/2026**, na branch `fix/limite-login-e-rota-unica`. Falta o merge. A regra é a RN22. Em 22/12/2026 não havia duplicatas em produção; repita a consulta abaixo antes do merge.

### Problema

`CreateRotaHandler` valida motorista, veículo e km inicial, mas não verifica se algum dos dois já está em rota. O `docs/contexto-api.md` (§4.3) registra isso para o veículo.

`UpdateRotaHandler` tem a mesma brecha: permite passar uma rota aberta para um veículo ou motorista que já está em outra.

### Efeito

- O mesmo trecho pode ser contado duas vezes, distorcendo o km do mês e o R$/km.
- O abastecimento se vincula à rota aberta mais recente, que pode ser a errada.
- A RN11 ("só abastece o veículo da rota aberta") fica ambígua.

### Correção

**[BACKEND] 1. `CreateRotaHandler`.** Recusar com 422, **antes** de avançar o odômetro, que hoje é gravado antes da rota:

- Veículo: `"Este veículo já está em rota. Encerre a rota aberta antes de iniciar outra."`
- Motorista: `"Este motorista já tem uma rota aberta. Encerre-a antes de iniciar outra."`

Os métodos já existem em `IRotaRepository`: `ExisteRotaAtivaComVeiculoAsync` e `GetRotaAbertaDoMotoristaAsync`.

**[BACKEND] 2. `UpdateRotaHandler`.** Aplicar a mesma checagem, só se a rota editada estiver aberta e ignorando ela própria. `ExisteRotaAtivaComVeiculoAsync` precisa de um parâmetro `ignorarId`, como o de `ExistePlacaAsync`.

**[BACKEND] 3. Índices únicos.** Fecham a corrida entre duas aberturas simultâneas:

```csharp
entity.HasIndex(r => new { r.EmpresaId, r.CodigoVeiculo })
      .IsUnique()
      .HasFilter("\"Ativo\" AND \"DataFim\" IS NULL");

entity.HasIndex(r => new { r.EmpresaId, r.CodigoMotorista })
      .IsUnique()
      .HasFilter("\"Ativo\" AND \"DataFim\" IS NULL");
```

**[FRONTEND] 4.** Em `RotasPage` e `MinhasRotasPage`, desabilitar no seletor os veículos com `emRota`, com o texto "em rota". Na edição, manter habilitado o veículo da própria rota.

### Antes do deploy

A migration roda no boot da API. **Se já houver duplicatas em produção, a criação do índice falha e a API nova não sobe.** Rode antes, no banco de produção:

```sql
SELECT "EmpresaId", "CodigoVeiculo", COUNT(*)
FROM "Rota"
WHERE "Ativo" AND "DataFim" IS NULL
GROUP BY "EmpresaId", "CodigoVeiculo"
HAVING COUNT(*) > 1;

SELECT "EmpresaId", "CodigoMotorista", COUNT(*)
FROM "Rota"
WHERE "Ativo" AND "DataFim" IS NULL
GROUP BY "EmpresaId", "CodigoMotorista"
HAVING COUNT(*) > 1;
```

Se aparecer alguma linha, encerre as rotas sobrando pela tela antes do merge.

### Decisão pendente

- [x] A gestão pode registrar uma viagem antiga enquanto o veículo está em rota? Com esta correção, não: toda rota nasce aberta. **Adotado: a restrição foi aceita**, porque o km inicial menor que o odômetro já barra a maioria desses casos.

### Testes

- [x] Abrir com veículo em rota: 422, e o odômetro não muda.
- [x] Abrir com motorista em rota: 422.
- [x] Depois de encerrar, o mesmo veículo e o mesmo motorista abrem nova rota.
- [x] Editar a própria rota aberta sem trocar nada funciona.
- [x] Editar passando para veículo ou motorista ocupado: 422.
- [x] Rota aberta de outra empresa não interfere.
- [x] Integração: os dois índices recusam duplicata aberta e aceitam várias encerradas.
- [x] Rodar `scripts/seed-demo.ps1` numa empresa vazia. Ele abre rotas pela API e deve terminar com duas em andamento.

### Documentação

Criar a RN22 ("um veículo e um motorista têm no máximo uma rota aberta") no RFC e em `wiki/Requisitos.md`. Reescrever o item "Nada impede duas rotas ativas" em `docs/contexto-api.md` §4.3. Atualizar `wiki/Modelo-de-Dados.md` (índices) e `docs/contexto-web.md`.

---

## COR-03: corrigir manutenção concluída

> ✅ **Feito em 23/12/2026**, na branch `fix/limite-login-e-rota-unica`. Falta o merge. O item 4, opcional, não foi feito. O RFC não foi atualizado, porque está congelado.

### Problema

`UpdateManutencaoHandler` recusa tudo que não está pendente, e não existe outro endpoint para corrigir a conclusão. O custo é opcional ao concluir, e o dashboard avisa quando ele falta, mas não há como informá-lo depois.

### Efeito

A única saída é excluir a manutenção, agendar outra e concluir de novo. Isso apaga o registro original e deixa três eventos na auditoria no lugar de um.

### Correção

**[BACKEND] 1. Endpoint novo:** `PUT /api/v1/manutencao/{id}/conclusao`, para Admin e Supervisor, com `CorrigirConclusaoCommand` e handler próprios. O `PUT /manutencao/{id}` continua só para replanejar pendentes.

O corpo pode reusar `ConcluirManutencaoRequest` e seu validator, porque os campos e limites são os mesmos: km realizado, data, custo e observação.

**[BACKEND] 2. Regras do handler:**

- Manutenção inexistente ou de outra empresa: `null`, que vira 404.
- Status diferente de `Realizada`: 422, `"Só é possível corrigir uma manutenção concluída."`
- Veículo e tipo não mudam. Se estiverem errados, exclua e lance de novo.
- O odômetro só avança. Corrigir o km para baixo não o reduz.
- A observação enviada substitui a atual, inclusive vazia. Na conclusão, a vazia preserva a do agendamento.
- Auditoria: ação `Atualizou`, com o antes e o depois de km, data, custo, observação e odômetro. Monte o diff antes de alterar a entidade.

**[FRONTEND] 3.** Em `ManutencoesPage`:

- Criar a ação "Corrigir" nas linhas concluídas, com `pode.editarManutencoes`.
- Reusar o diálogo de conclusão, preenchido com os valores atuais.
- Invalidar `['manutencoes']`, `['custos']` e `['veiculos']`.
- Criar `corrigirConclusao` em `src/api/manutencoes.ts`.

**[FRONTEND] 4.** Opcional: fazer o alerta "Sem custo" do dashboard abrir `/manutencoes` já filtrado nas concluídas.

### Decisão pendente

- [x] Haverá prazo para corrigir? Mudar o custo de um mês antigo altera relatórios já consultados. **Adotado: sem prazo**, porque a auditoria registra a mudança.

### Testes

- [x] Informar o custo que faltava: a manutenção entra nas somas e sai da contagem "sem custo".
- [x] Corrigir uma pendente: 422.
- [x] Km maior avança o odômetro; km menor não o reduz.
- [x] A auditoria traz só os campos que mudaram.
- [x] Manutenção de outra empresa: 404.
- [x] Controller: 200, 400 e 404. O 422 sai do handler.
- [x] Front: "Corrigir" não aparece para Operador, para Motorista nem em linha pendente.

### Documentação

`docs/contexto-api.md` (§5, auditoria e endpoints), `docs/contexto-web.md` (tela, mapa de endpoints e invalidações), `wiki/Referencia-da-API.md` e a RF22 em `wiki/Requisitos.md` e no RFC.

---

## Verificação de cada correção

- API, em `apps/api`: `dotnet build Frota360.slnx` e `dotnet test`, com o Docker ligado.
- Front, em `apps/web`: `npm run lint`, `npm run build` e `npm run test:cov`.

## Prompt para as correções

Trocar o ID e rodar uma correção por vez:

```
Leia PLANO-CORRECOES-FROTA360.md e os CLAUDE.md da raiz, de apps/api e de apps/web.
Execute a COR-01, e só ela.

Antes de codar, confirme no código atual que o problema ainda existe e me pergunte
a decisão pendente da correção. Escreva primeiro os testes que falham, depois a
correção. No fim, rode build, lint e testes dos dois apps, atualize a documentação
listada e me diga o que mudou e o que ficou pendente. Não faça commit.
```

---

# Parte 2: melhorias

Da mais fácil para a mais difícil. O tamanho é uma estimativa relativa, não um prazo: P (pequeno), M (médio), G (grande), GG (muito grande).

| ID | Melhoria | Tamanho | Piloto com nosso primeiro cliente | Situação |
|---|---|---|---|---|
| MEL-01 | Inativar veículo | P | | ✅ Feito |
| MEL-02 | Exportar para Excel | P | | ✅ Feito |
| MEL-03 | Manutenção que se repete | P | Sim | ✅ Feito |
| MEL-04 | Aviso antes da data | P | Sim | ✅ Feito |
| MEL-05 | Alertas por e-mail | M | Sim | ✅ Feito |
| MEL-06 | Documentos e CNH | M | Sim | ✅ Feito |
| MEL-07 | Multa com motorista identificado | M | Sim | ✅ Feito |
| MEL-08 | Detector de abastecimento estranho | M | | ✅ Feito |
| MEL-09 | Importar planilha | M | | ✅ Feito |
| MEL-10 | Checklist de saída por QR Code | M/G | | |
| MEL-11 | Foto da nota preenche o abastecimento | G | | |
| MEL-12 | Reserva de veículos | G | | |
| MEL-13 | Uso sem internet | G | | |
| MEL-14 | Lançamento por WhatsApp | G | | |
| MEL-15 | Entregas com várias paradas | GG | | |
| MEL-16 | Rastreador e telemetria | GG | | |
| MEL-17 | Previsão de falhas e custos | GG | | |
| MEL-18 | Controle de barris e chopeiras | GG | A validar | |

**Dependências**

- MEL-03 e MEL-04 vêm antes da MEL-05, que envia os avisos delas.
- MEL-06 reaproveita o envio da MEL-05.
- MEL-10 e MEL-11 precisam de armazenamento de fotos, que não existe hoje.
- MEL-14 reaproveita a leitura de imagem da MEL-11.
- MEL-17 depende de muitos meses de dados reais.

## Rápidas

### MEL-01: inativar veículo

> ✅ **Feito em 23/12/2026** e testado. Falta o commit e o merge. A regra é a RN23. Despesa continua liberada para veículo inativo, porque multa e IPVA podem chegar depois da venda.

Tira das listas e dos seletores o carro vendido ou parado, sem perder o histórico. Hoje, veículo com histórico não pode ser excluído nem escondido.

- **Já existe:** o mesmo padrão "ativo/inativo" nos catálogos.
- **Falta:** o campo no veículo e o filtro nas telas.

### MEL-02: exportar para Excel

> ✅ **Feito em 23/12/2026** e testado. Falta o commit e o merge. O limite é de 10.000 linhas por arquivo; acima disso, o sistema pede um período menor.

Baixa custos, abastecimentos, despesas e manutenções em planilha, com os filtros da tela. Atende quem presta contas ao financeiro.

- **Já existe:** as consultas com filtros.
- **Falta:** gerar o arquivo e permitir exportar além de uma página.

### MEL-03: manutenção que se repete

> ✅ **Feito em 23/12/2026** e testado. Falta o commit e o merge. A próxima vem sugerida no diálogo de conclusão, e o usuário ajusta ou desmarca. Em "Nova manutenção", a sugestão conta da última vez que o veículo fez aquele serviço; se nunca fez, é o próximo múltiplo do intervalo no odômetro (9.999 km → 10.000 km). Os tipos já cadastrados estão sem intervalo em meses: é preciso preenchê-lo em "Tipos de manutenção".

Ao concluir uma manutenção, o sistema agenda a próxima. Exemplo: óleo trocado aos 50.000 km gera outro aviso para 60.000 km.

- **Já existe:** o intervalo em km no tipo de manutenção, usado só como sugestão.
- **Falta:** criar a próxima na conclusão, com opção de recusar, e o intervalo em meses.

### MEL-04: aviso antes da data

> Junto entrou a **RN24** (23/12/2026): km previsto deixou de ser obrigatório para tipos que vencem só por tempo, como bateria. Tem migration (`ManutencaoSemKmPrevisto`): depois que existir manutenção sem km, a versão anterior da API falha ao lê-la, então o rollback de imagem não é seguro.

> ✅ **Feito em 23/12/2026** e testado. Falta o merge. A antecedência é de 15 dias, fixa para todas as empresas. A fila passou a ordenar por km e prazo na mesma escala: a que vence amanhã fica na frente mesmo com km sobrando.

"Vencendo" passa a considerar também a data. Hoje ele só olha os 500 km finais: uma manutenção marcada para amanhã aparece em dia.

- **Já existe:** a data prevista e o cálculo da situação na leitura.
- **Falta:** definir a antecedência (sugestão: 15 dias) e mudar a regra na API e no front, que têm a mesma constante de km.

## Médias

### MEL-05: alertas por e-mail

> ✅ **Feito em 23/12/2026** e testado. Falta o merge. É a RN25: segunda-feira às 7h, para Admin e Supervisor, que podem desligar no perfil; sem pendência, nada é enviado. **Antes do merge**, confirme que `Resend__ApiKey` está no `.env` da instância.

Envia à gestão um resumo semanal do que está vencendo ou atrasado. O alerta deixa de depender de alguém abrir o sistema.

- **Já existe:** o envio de e-mail pelo Resend.
- **Falta:** um agendador, a escolha de quem recebe e um registro para não enviar em dobro.

### MEL-06: documentos e CNH

> ✅ **Feito em 23/12/2026** e testado. Falta o merge. É a RN27: tela Documentos, bloco no dashboard, contagem no e-mail semanal e validade da própria CNH no perfil. O aviso começa 30 dias antes. Só Admin e Supervisor cadastram e renovam. Guardar o arquivo do documento ficou de fora.

Controla vencimento de licenciamento, seguro e habilitação, com aviso antecipado. Aparece em todos os concorrentes comparados.

- **Já existe:** a tela e a lógica de alertas, como modelo.
- **Falta:** o cadastro de documentos de veículo e motorista. Guardar o arquivo pode ficar para depois.

### MEL-07: multa com motorista identificado

> ✅ **Feito em 23/12/2026** e testado. Falta o merge. É a RN26: "Identificar condutor", em Despesas. As rotas passaram a gravar hora; as anteriores têm só o dia, por isso aparecem como "possíveis", não confirmadas. O controle do prazo de 30 dias para indicar o condutor (CTB, art. 257) ficou para depois: hoje a tela só lembra dele.

A gestão informa veículo, data e hora da multa, e o sistema mostra quem estava com o carro. Responde a uma dor relatada pelo nosso primeiro cliente: saber quem usou cada veículo.

- **Já existe:** rotas com motorista, veículo e período, e a despesa do tipo multa.
- **Falta:** registrar a hora de saída e de chegada, porque a tela de rotas pede só a data, e a busca por momento.
- **Depende da COR-02:** com duas rotas abertas no mesmo carro, a resposta fica ambígua.

### MEL-08: detector de abastecimento estranho

> ✅ **Feito em 29/12/2026** e testado. Falta o commit e o merge. É a RN29: o sistema avisa, mas não bloqueia. Todos veem o aviso ao lançar; na lista, só a gestão, e Admin e Supervisor marcam como conferido. O aviso de litros acima do tanque só aparece depois de cadastrar a capacidade em cada veículo. O de consumo precisa de histórico e pode aparecer à toa quando o tanque não é enchido.

Avisa quando o consumo foge do padrão do veículo, os litros passam do tanque ou o odômetro dá um salto. Ajuda a achar erro de digitação e desvio de combustível.

- **Já existe:** litros, preço, odômetro e cálculo de km/l.
- **Falta:** a capacidade do tanque no veículo e as regras de comparação. Começa com regra simples, sem IA.
- **Cuidado:** o texto deve dizer "confira", nunca acusar o motorista.

### MEL-09: importar planilha

> ✅ **Feito em 29/12/2026** e testado. Falta o commit e o merge. É a RN30: baixar o modelo, conferir e importar, em `/importar`. Uma linha com erro barra a planilha inteira, e o que já existe é ignorado. Motoristas entram por convite, só pelo Admin, até 50 por vez. Arquivos maliciosos são recusados; as proteções estão no ADR-017.

Carrega veículos, motoristas e manutenções de um Excel, mostrando os erros antes de gravar. A landing já promete essa importação na implantação.

- **Já existe:** as validações de cada cadastro.
- **Falta:** a leitura do arquivo, um modelo de planilha e a tela de conferência.

### MEL-10: checklist de saída por QR Code

O motorista lê o código colado no carro, responde a uma lista curta e fotografa danos. Registra o estado do veículo antes de cada uso.

- **Já existe:** o acesso do motorista pelo navegador.
- **Falta:** o modelo de checklist, o armazenamento de fotos e a ligação com a rota.

## Grandes

### MEL-11: foto da nota preenche o abastecimento

O motorista fotografa a nota, e a IA lê litros, preço, posto e número. Ele só confere e confirma.

- **Já existe:** o formulário e as validações de abastecimento.
- **Falta:** o serviço de leitura de imagem, o armazenamento da foto e o controle do custo por leitura.

### MEL-12: reserva de veículos

Agenda que mostra qual carro está livre e quem reservou. Útil quando várias pessoas dividem poucos veículos.

- **Já existe:** a indicação de veículo em rota.
- **Falta:** a agenda, a regra de conflito e a passagem de reserva para rota.

### MEL-13: uso sem internet

O motorista lança rota e abastecimento na estrada, e tudo é enviado quando o sinal volta.

- **Já existe:** o sistema no navegador do celular.
- **Falta:** guardar os dados no aparelho, sincronizar e resolver conflitos, sobretudo de odômetro.

### MEL-14: lançamento por WhatsApp

O motorista manda a foto da nota ou do painel, e o sistema registra e responde com a confirmação. Dispensa abrir o sistema.

- **Já existe:** as regras de abastecimento e de rota.
- **Falta:** a integração oficial com o WhatsApp, ligar cada telefone a um usuário e o fluxo de confirmação.

## Muito grandes

### MEL-15: entregas com várias paradas

Monta o roteiro do dia com vários clientes, registra o comprovante e calcula o custo por entrega.

- **Já existe:** o cálculo de trajeto entre dois pontos.
- **Falta:** paradas, ordem de visita, clientes e comprovante com foto ou assinatura.

### MEL-16: rastreador e telemetria

Mostra a localização e atualiza o km sem digitação. Já existe um plano com aparelho Suntech (TEL-01 a TEL-20).

- **Antes de começar:** confirmar que algum cliente pagaria por isso e comparar o aparelho próprio com a integração a um rastreador de terceiros.

### MEL-17: previsão de falhas e custos

Aponta qual veículo tende a dar problema e quando vale mais trocar do que consertar.

- **Já existe:** o histórico de km, manutenção e custo.
- **Falta:** volume de dados. Um primeiro passo sem IA é comparar o custo por km de cada veículo com a média da frota.

### MEL-18: controle de barris e chopeiras

Mostra com quem está cada equipamento emprestado, desde quando e quem deve devolver. É uma ideia para empresas de bebidas e seria quase outro produto.

- **Antes de começar:** perguntar ao nosso primeiro cliente como controla isso hoje e confirmar se outras empresas têm a mesma dor.

## Caminho sugerido

1. **Piloto no nosso primeiro cliente:** MEL-03, MEL-04, MEL-05, MEL-06 e MEL-07. Atacam a manutenção e a dúvida de quem usou cada carro.
2. **Entrada de novos clientes:** MEL-01, MEL-02, MEL-09 e MEL-10.
3. **Aposta de longo prazo:** MEL-08, MEL-11 e MEL-14, nessa ordem. O motorista manda uma foto, e o sistema registra, confere e avisa.

Os demais itens só entram quando um cliente pedir. Antes de um item G ou GG feito para o nosso primeiro cliente, confirme o interesse com outras empresas.

## Prompt para as melhorias

```
Leia a Parte 2 de PLANO-CORRECOES-FROTA360.md e os CLAUDE.md da raiz, de apps/api
e de apps/web. Quero planejar a MEL-03, sem escrever código ainda.

Confira no código o que já existe. Depois me traga: as regras de negócio, as decisões
que preciso tomar, as mudanças por camada, os testes, a documentação e o que pode dar
errado com os dados já gravados. Separe em tarefas pequenas, com ID e tamanho.
```

---

# Parte 3: diferenciais e indicadores

Ideias que não apareceram nas páginas públicas dos concorrentes consultadas em dezembro de 2026. Isso não garante que sejam inéditas, porque nenhum sistema foi testado.

| ID | Item | Tipo | Tamanho | Depende de | Situação |
|---|---|---|---|---|---|
| DIF-01 | Km sem explicação | Diferencial | P/M | COR-02 | ✅ Feito |
| DIF-02 | Dossiê do veículo | Diferencial | M | | ✅ Feito |
| DIF-03 | Confiança dos dados | Diferencial | M | | ✅ Feito |
| DIF-04 | Km/l por posto | Diferencial | M | | ✅ Feito |
| DIF-05 | Melhor dia para parar | Diferencial | M/G | COR-02 | |
| DIF-06 | Pergunte à frota | Diferencial | G | | |
| IND-01 | Manutenção no prazo | Indicador | P/M | | ✅ Feito |
| IND-02 | Uso da frota | Indicador | P/M | COR-02 | ✅ Feito |
| IND-03 | Custo por km contra a média | Indicador | P | | ✅ Feito |
| IND-04 | Preço médio do litro por posto | Indicador | P | | ✅ Feito |
| IND-05 | Percentual de km sem explicação | Indicador | P | DIF-01 | ✅ Feito |

**Começar por:** DIF-01 e IND-01. O primeiro responde à dor de uso indevido relatada pelo nosso primeiro cliente; o segundo mostra se o Frota360 está resolvendo a manutenção.

## Diferenciais

### DIF-01: km sem explicação

> ✅ **Feito em 29/12/2026** e testado. Falta o commit e o merge. É a RN31: em `/rotas`, uma faixa e a aba "Km sem rota" mostram os intervalos de mais de 10 km, e Admin ou Supervisor explica cada um. Os km de abertura e de encerramento deixaram de vir preenchidos. Limite: quem copia o último km registrado ainda esconde o uso.

Compara o km final de uma rota com o km inicial da próxima do mesmo veículo. Se o carro andou 80 km no intervalo, ninguém registrou esse uso.

- **Já existe:** km inicial e final de cada rota.
- **Falta:** o cálculo, um limite de tolerância e a lista de intervalos para conferir.
- **Cuidado:** pode ser só rota esquecida. O texto deve pedir para conferir, nunca acusar.

### DIF-02: dossiê do veículo

> ✅ **Feita em 29/12/2026** e testada. Falta o commit e o merge. É a RN39: `/veiculos/:id/dossie`, em versão para terceiros e interna, com o PDF pela impressão do navegador. O veículo ganhou o ano do modelo, opcional.

Gera um PDF com km, manutenções e custos do carro. Serve para valorizar a revenda e prestar contas.

- **Já existe:** o histórico por veículo.
- **Falta:** o modelo do documento e a geração do PDF. Não incluir nome de motorista na versão para terceiros.

### DIF-03: confiança dos dados

> ✅ **Feita em 29/12/2026** e testada. Falta o commit e o merge. É a RN38: "N pontos para conferir" em `/custos` e nos cinco indicadores, com o texto do que falta e o link para corrigir. Sem nota de confiança.

Mostra ao lado do número se ele está completo. Exemplo: "este R$/km ignora 3 manutenções sem custo".

- **Já existe:** a contagem de manutenções sem custo e o alerta de veículo sem abastecimento.
- **Falta:** reunir os sinais em uma regra única e exibi-la junto de cada indicador.

### DIF-04: km/l por posto

> ✅ **Feita em 29/12/2026** e testada. Falta o commit e o merge. É a RN40: bloco "Rendimento por posto" em `/indicadores/combustivel`, nos últimos seis meses, com cada veículo comparado a ele mesmo. Mínimo de 10 trechos e diferença de 5%.

Mostra em qual posto o combustível rende mais, não só onde é mais barato.

- **Já existe:** posto, litros e odômetro de cada abastecimento.
- **Falta:** ligar o consumo de cada trecho ao posto do abastecimento anterior.
- **Cuidado:** tanque parcial e poucos registros distorcem o resultado. Exigir um mínimo de abastecimentos antes de mostrar.

### DIF-05: melhor dia para parar

Sugere quando fazer a manutenção, pelos dias da semana em que o carro costuma rodar menos.

- **Já existe:** as datas das rotas e o km restante para a manutenção.
- **Falta:** o cálculo do padrão de uso e a estimativa de quando o km previsto será atingido.

### DIF-06: pergunte à frota

Responde em português a perguntas como "qual carro mais gastou este mês?", com os dados da empresa.

- **Já existe:** as consultas de custos, rotas e manutenções.
- **Falta:** a integração com um modelo de IA e o controle de custo.
- **Cuidado:** a IA deve usar só consultas prontas, que já respeitam empresa e papel. Nunca dar a ela acesso direto ao banco.

## Indicadores

> ✅ **IND-01 feito em 29/12/2026** e testado. Falta o commit e o merge. É a RN32, na tela nova `/indicadores`: percentual do mês, meta (90% de início, o Admin muda), mês anterior e as manutenções da conta.

> ✅ **Categorias de veículo feitas em 29/12/2026** (RN33) e testadas. Falta o commit e o merge. São a base do IND-03, que compara cada veículo com a média da categoria dele.

> ✅ **IND-02 a IND-05 feitos em 29/12/2026** (RN34 a RN37) e testados. Falta o commit e o merge. `/indicadores` virou um painel de cinco cartões, com o detalhe em endereço próprio. Metas iniciais: km sem rota até 5%, combustível até 3% acima do posto mais barato, uso mínimo de 70% e custo por km até 20% acima da média da categoria.

Uma tela nova com cinco números. Custo do mês, R$/km, km/l e atrasos continuam onde estão.

| ID | Cálculo | Cuidado |
|---|---|---|
| IND-01 | Concluídas até o km e a data previstos ÷ (concluídas no período + pendentes atrasadas) | Sem as atrasadas na conta, deixar de fazer manutenção melhoraria o número |
| IND-02 | Dias com rota ÷ dias de segunda a sexta, por veículo | Rota esquecida aberta infla o resultado |
| IND-03 | R$/km do veículo em três meses contra a média da categoria | Comparar veículos da mesma categoria |
| IND-04 | Valor pago acima do posto mais barato do mês | Separar por tipo de combustível |
| IND-05 | Km sem explicação ÷ km total do período | O km total soma as rotas e os intervalos |

**Regras da tela**

- Todo indicador tem comparação com o mês anterior, uma meta e um clique que leva aos registros por trás do número.
- A meta é definida por empresa; as cinco estão em `Empresa.Metas`.
- Sem dados suficientes, mostrar "—", nunca zero.
- Só a gestão vê, como na tela de custos.
- Não criar ranking de motoristas no começo. Rotas e cargas diferentes tornam a comparação injusta, e o motorista pode parar de lançar os dados.

**Medir desde o primeiro dia:** registrar a situação do nosso primeiro cliente antes do piloto. O antes e depois do IND-01 pode virar o principal argumento de venda.

**Conflito com o redesign:** criar a tela depois do PR 1 do plano de redesign, já com o visual novo.

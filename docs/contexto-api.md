# Contexto geral da API Frota360

Panorama da aplicação: arquitetura, fluxos de negócio, endpoints e infraestrutura.

## O que é

API REST .NET 10, multi-tenant por empresa, para gestão de frota: veículos, motoristas, rotas, catálogo de tipos de manutenção e manutenções. Clean Architecture em 4 projetos + testes.

| Projeto | Papel |
|---|---|
| `Frota360.Domain` (`apps/api/src/Domain`) | Entidades, enums, `ApiResponse<T>`, `ResultadoPaginado<T>`, `Roles`, `AcoesAuditoria`/`EntidadesAuditadas`, interfaces de repositório/serviço. Zero pacotes. |
| `Frota360.Application` (`apps/api/src/Application`) | CQRS manual (`UseCases/`), `Services/` (auth/convite/usuário/backoffice), DTOs, validators FluentValidation |
| `Frota360.Infrastructure` (`apps/api/src/Infrastructure`) | EF Core + PostgreSQL (Npgsql), repositórios, JWT, e-mail (Resend), migrations |
| `Frota360.Api` (`apps/api/src/Api`) | Controllers, `ExceptionMiddleware`, `CurrentUserService`, Program |

## Pipeline de um request

```
HTTP → ExceptionMiddleware → Serilog → CORS → RateLimiter → Auth/Authorization → Controller
Controller: valida IValidator<T> → 400 | dispatcher.SendAsync(Command/Query)
  Dispatcher (reflexão sobre DI) → IRequestHandler<TReq,TResp>
    Handler: lê currentUser.EmpresaId → repositório → entidade → .ToResponse()
Controller embrulha em ApiResponse<T>
```

O `Dispatcher` (`apps/api/src/Application/Abstractions/Messaging/Dispatcher.cs`) resolve `IRequestHandler<,>` fechado no contêiner — handlers são varridos por assembly em `ApplicationExtensions.cs:41`, então nunca precisam de registro manual (o preço: handler faltando quebra em runtime, não em compilação).

**Erros** (`apps/api/src/Api/Middlewares/ExceptionMiddleware.cs:33`): `InvalidOperationException` → **422 com a mensagem literal** (é texto para o usuário final), `KeyNotFoundException` → 404, `ArgumentNullException` → 400, resto → 500 genérico. Handler retorna `null`/`false` para "não encontrado" e o controller devolve 404.

## Isolamento multi-tenant

Toda entidade tem `EmpresaId`. O valor vem **só** do claim `empresaId` do JWT via `CurrentUserService` — nunca do corpo/rota/query. Não há query filter global no EF: cada método de repositório recebe e filtra por `empresaId`. Índices únicos são compostos (`(EmpresaId, Nome)`, `(EmpresaId, CPF)` filtrado em `Usuario`); exceção é `Usuario.Email`, único global.

O padrão correto de FK está em `CreateManutencaoHandler.cs:30-33`: resolve `VeiculoId`/`TipoManutencaoId` via `GetByIdAsync(id, empresaId)` antes de gravar, então id de outra empresa simplesmente "não existe".

`LogAuditoria` entrou como mais um ponto de isolamento: o `EmpresaId` é gravado do claim por `AuditoriaService` e `ILogAuditoriaRepository.ConsultarAsync(empresaId, filtro)` não tem sobrecarga sem ele — o `empresaId` é parâmetro separado, fora do record de filtro, justamente para que nenhum caminho consiga montar uma consulta sem escopo.

### Segundo eixo: o próprio usuário (role Motorista)

**Não existe entidade `Motorista`.** Um motorista é um `Usuario` com `Role = Motorista`, e `Rota.CodigoMotorista` é uma FK para `Usuario` (`Restrict`: usuário nunca é excluído, só desativado, então o histórico de rotas não some por acidente).

Para essa role o escopo é duplo — empresa **e** o próprio usuário, os dois vindos do token, sem claim extra: o `sub` já identifica o motorista.

- `GET /rota/minhas` → `IRotaRepository.GetAllByMotoristaAsync(empresaId, currentUser.UsuarioId)`.
- `POST /rota` → `CreateRotaHandler` ignora o `CodigoMotorista` do corpo e grava o `UsuarioId`.
- `POST /rota/{id}/encerrar` → rota de outro motorista devolve `null` → **404**, não 403: para quem não é dono dela, a rota não existe.

- `GET /abastecimento` → o handler aplica `motoristaId` do token quando quem consulta é motorista, sobrescrevendo o filtro do cliente; `PUT`/`GET /{id}` de lançamento de **outro motorista** devolvem `null` → **404**. `POST` ignora o `MotoristaId` do corpo para essa role e grava o do token, e recusa veículo diferente do da rota aberta (422).

`CurrentUserExtensions.EhMotorista()` (`Application/Common`) é o único auxiliar que sobrou — não há vínculo a resolver nem estado inconsistente possível.

Quem resolve o `CodigoMotorista` de uma rota usa `IUsuarioRepository.GetMotoristaByIdAsync(id, empresaId)`, que filtra **empresa e role**: um usuário de outra empresa, ou um Supervisor, simplesmente "não existe" como motorista e cai no mesmo 422 `"Motorista {id} não encontrado."`.

### FK do request resolvida pela empresa (RN07)

Rota, manutenção, abastecimento e despesa resolvem toda FK do corpo com `currentUser.EmpresaId` antes de gravar. A rota resolve motorista e veículo por `GetByIdAsync(id, currentUser.EmpresaId)` antes de gravar: id inexistente **ou de outra empresa** cai no mesmo 422 (`"Motorista {id} não encontrado."` / `"Veículo {id} não encontrado."`), sem distinguir os dois casos para quem chama.

`UsuarioService` e `AuthService` chamam `GetByIdAsync(usuarioId)` sem `empresaId` — não é o mesmo padrão: `usuarioId` vem do claim do próprio JWT, não do corpo, e `Usuario` é justamente a entidade que resolve a empresa.

## Fluxos

### 1. Provisionamento (venda assistida)
`POST /backoffice/empresa` com header `X-Backoffice-Key` → cria `Empresa`, semeia os 10 `TiposManutencaoPadrao` e os 7 `TiposDespesaPadrao`, e dispara convite de Admin. Sem `Backoffice:ApiKey` configurada, o endpoint responde 401 sempre.

### 2. Convite → conta
Admin cria convite (token aleatório de 64 bytes, **só o hash SHA vai ao banco**, validade 7 dias, convites pendentes anteriores do mesmo e-mail são apagados) → e-mail com link `{Frontend}/convite?token=` → `POST /convite/aceitar` (anônimo) cria o `Usuario` já com role do convite e devolve sessão autenticada — token e refresh token via cookie (ver §3), sem exigir login.

**`POST /convite/consultar`** (anônimo, 28/09/2026) lê o convite pelo token **sem consumi-lo** e devolve `ConviteConsultadoResponse` — `NomeEmpresa`, `Email`, `Nome`, `Role`, `ExpiraEm` — para a tela de aceite dizer de que empresa é o convite antes de a conta existir. A validade é a mesma do aceite (`BuscarConviteValidoAsync`: existe, não utilizado, não expirado); fora disso, **404** "Este convite é inválido, já foi utilizado ou expirou.". É POST, e não GET com query string, para o token — a credencial de quem ainda não tem senha — ficar fora da URL e, com ela, dos logs. Está na mesma política de rate limit `auth` (10/min por IP) das outras rotas anônimas. A resposta não carrega id de empresa, quem convidou nem hash: só o que o dono do link precisa ver.

**Se o envio do e-mail falhar, o convite é removido** (29/12/2026), em qualquer origem: sem isso sobrava um convite pendente cujo link ninguém recebeu.

**`Convite.Nome`** (`varchar(100)`, opcional) só é preenchido pela importação de planilha (§ Importação). Serve para a lista de convites e para pré-preencher o aceite; o nome da conta é o que a pessoa confirmar.

**Convite de motorista não tem nada de especial:** é e-mail + `Role = Motorista`, como qualquer outra role. O aceite (`POST /convite/aceitar`) aceita ainda `CPF` e `DataNascimento` **opcionais**, que a própria pessoa informa. Em branco viram nulo, e não string vazia: o índice único filtrado `(EmpresaId, CPF)` depende disso para não colidir entre quem não informou. Depois do aceite, esses mesmos campos se corrigem em `PUT /usuario/perfil` (§4.2).

### 3. Auth
Login BCrypt → JWT de 1h (claims `sub`, `email`, `name`, `jti`, `empresaId`, `role`) + refresh token de 7 dias rotacionado a cada uso (hash no banco). `esqueci-senha` responde neutro sempre (não revela se o e-mail existe) — **inclusive quando o envio falha**: o `AuthService` captura a exceção do `IEmailService` e só loga, porque um erro ali apareceria apenas para e-mail cadastrado —, token de 30 min; redefinir senha **derruba o refresh token**. Esses endpoints têm rate limit de 10/min por IP; o `refresh` tem o próprio, de 30/min, para a renovação automática das telas não gastar o limite do login.

**Token e refresh token nunca chegam ao corpo da resposta nem a `localStorage`/`sessionStorage` do front** (mitiga exfiltração por XSS — era o achado do React Doctor `auth-token-in-web-storage`). `Login`, `Refresh` e `Convite.Aceitar` devolvem só `SessaoResponse` (nome/e-mail/role e, desde 28/09/2026, `NomeEmpresa` — o front o exibe no cabeçalho) no JSON; os dois segredos saem em cookie `HttpOnly; Secure; SameSite=None` (`Frota360.Api.Services.SessaoCookies`, nomes em `Domain.Common.CookiesDeSessao`), com validade espelhando a do próprio token (1h) e do refresh (7 dias). `SameSite=None` porque front e API vivem em origens diferentes (portas em dev, domínios em produção) — exige `Secure`, e as duas bindings de dev (7271/5062) e a de produção já falam HTTPS. `JwtBearerEvents.OnMessageReceived` lê o JWT do cookie quando não há header `Authorization` (que continua funcionando para Scalar/curl/clientes externos). `POST /auth/refresh` não recebe mais corpo: o refresh token vem só do cookie, que o navegador anexa sozinho — JavaScript nunca o vê. `Logout` limpa os dois cookies além de revogar o refresh token no banco.

Internamente, `AuthService`/`ConviteService` continuam devolvendo o DTO `AuthResponse` (com `Token`/`RefreshToken`) como sempre — só o `AuthController`/`ConviteController` o convertem para `SessaoResponse` (`AuthResponseMappings.ToSessaoResponse()`) depois de mover os dois segredos para o cookie. Layers e testes de `AuthService`/`ConviteService` não mudaram.

### 4. Gestão de usuários (só Admin)
Alterar role ou desativar. Ambos revogam a sessão (forçam novo login para o token refletir a mudança) e barram deixar a empresa sem admin ativo — `UsuarioService.cs`. `Motorista` é uma role como as outras: promover e rebaixar funcionam igual.

### 4.1 Papéis

| Role | Alcance |
|---|---|
| `Admin` | Tudo. Único que administra usuários, convites e auditoria. |
| `Supervisor` | Cadastro completo — cria, edita **e exclui** veículos, rotas, manutenções, lançamentos e catálogos. Não administra usuários nem vê a auditoria. |
| `Operador` | Visualiza a frota e opera rotas (abre, edita, encerra). |
| `Motorista` | Opera **só as próprias rotas** (`GET /rota/minhas`, `POST /rota`, `POST /rota/{id}/encerrar`, e o km do mês em `GET /rota/resumo`, recortado por ele) e **lê** veículos e manutenções (`GET /veiculo`, `GET /manutencao`) — precisa saber o estado do caminhão que vai pegar. O `Custo` da manutenção é omitido para ele. Convite, promoção e rebaixamento são iguais aos das demais roles. |

`Roles.Gestao` (`Admin,Supervisor,Operador`) é a constante usada nos `[Authorize]` que barram o motorista: controllers de motorista, manutenção e tipo de manutenção inteiros, e os endpoints de gestão de rota. `VeiculoController` fica de fora de propósito — leitura aberta, escrita restrita como antes.

### 4.2 Perfil — o próprio cadastro (qualquer autenticado)

As duas devolvem `PerfilResponse` — o `UsuarioResponse` mais `NomeEmpresa`, `CnpjEmpresa` e `ValidadeCnh`, só leitura, lidos por `IEmpresaRepository.GetByIdAsync` (a entidade `Usuario` não tem navegação para `Empresa`). A listagem de `/usuario` continua em `UsuarioResponse`: repetir a empresa em cada linha não diria nada.

`GET /usuario/perfil` e `PUT /usuario/perfil` são as **duas únicas ações do `UsuarioController` que não são Admin** — por isso o `[Authorize(Roles = Admin)]` saiu da classe e foi para cada ação administrativa: atributos de classe e de ação combinam por **E**, e na classe ele barraria o motorista aqui também.

O `PUT` edita **nome, CPF e data de nascimento** do dono do token. Três decisões, todas defensáveis no §6.5 do RFC:

- **O alvo vem do claim `sub`, nunca do corpo.** Não existe `PUT /usuario/{id}` administrativo: o direito de correção (LGPD, Art. 18, III) é do titular, e um Admin editando dado pessoal alheio abriria uma superfície que precisaria de justificativa própria. É autoatendimento ou nada.
- **O e-mail fica de fora.** É a chave de login e mexeria em convite, refresh token e no índice único global de `Usuario.Email`. Trocar e-mail seria outro caso de uso, com reverificação.
- **`RecebeResumoSemanal` é `bool?` no request**: nulo mantém a preferência, para um cliente antigo não desligar nem religar o e-mail de ninguém.
- **CPF em branco grava `null`.** Colisão com outro usuário da mesma empresa vira 422 antes de o índice único estourar (`IUsuarioRepository.ExisteCpfNaEmpresaAsync`).

O `GET` existe porque `GET /usuario` é Admin-only: sem ele um Motorista não teria **nenhum** caminho para ler os próprios dados, e a tela de correção abriria em branco — a "correção" viraria sobrescrita cega.

A sessão **não** é revogada (diferente da troca de papel): mudar o próprio nome não amplia nem reduz acesso. O efeito colateral é que o claim `name` do token — e portanto o nome desnormalizado nas linhas de auditoria seguintes — só reflete o novo valor no próximo refresh.

### 4.3 Veículo — placa, exclusão e "em rota"

- **`EmRota` é derivado na leitura**, como `Atrasada` na manutenção: existe rota com aquele veículo em que `Ativo && DataFim is null`. **Não é coluna** — o estado vive na tabela `Rota`, e persistir uma cópia daria um "em rota" envelhecido na primeira rota encerrada fora do fluxo. `VeiculoMappings.ToResponse(this Veiculo v, bool emRota)` recebe o valor por **parâmetro obrigatório**, sem default: o dado vem do lado oposto da FK (`Veiculo` não tem coleção de rotas), e um `false` implícito num handler novo passaria despercebido, mostrando "Disponível" para um carro na estrada.
- Dois métodos alimentam isso, ambos filtrando `Ativo && DataFim == null`: `IRotaRepository.GetVeiculosEmRotaAsync(empresaId)` — uma consulta para a listagem inteira, evitando N+1 — e `ExisteRotaAtivaComVeiculoAsync(empresaId, veiculoId, ignorarId)` para um veículo só. ⚠️ **Não confunda com `ExisteComVeiculoAsync`**, que ignora o estado da rota de propósito: é a guarda da RN08, onde uma rota encerrada continua sendo histórico que aponta para o veículo.
- O índice `(EmpresaId, Ativo, CodigoVeiculo)` na tabela `Rota` existe por causa dessa consulta, que roda em toda listagem de veículos. Ele substitui o índice de FK `(EmpresaId)` que o EF criava sozinho — o composto o cobre como prefixo.
- **No máximo uma rota aberta por veículo e por motorista (RN22, 23/12/2026).** `RegrasDeRota.ExigirVeiculoEMotoristaLivresAsync` recusa com 422 na abertura, **antes** de avançar o odômetro, e na edição de rota aberta, ignorando a própria. Editar rota **encerrada** não checa: é correção de histórico. Dois índices únicos parciais em `Rota` — `(EmpresaId, CodigoVeiculo)` e `(EmpresaId, CodigoMotorista)`, ambos com filtro `"Ativo" AND "DataFim" IS NULL` — fecham a corrida entre duas aberturas simultâneas; quem perde a corrida recebe 500, como nos demais índices únicos. Consequência aceita: não dá para registrar uma viagem antiga enquanto o veículo ou o motorista está em rota, porque toda rota nasce aberta.


- **Placa (RN09).** Formato Mercosul (`ABC1D23`) ou antigo (`ABC1234`), nos dois validators. A comparação é **case-insensitive** e o handler grava sempre em maiúsculas (`Trim().ToUpperInvariant()`): a RN09 é regra de formato, não de caixa — recusar `abc1d23` com 422 puniria um cliente da API por algo que só o front normalizava. No update, a normalização acontece **antes** do `AlteracoesBuilder`, senão reenviar a mesma placa em caixa diferente entraria no diff como alteração fantasma.
- **Placa única por empresa (RN02) — 13/11/2026.** Estava no RFC desde a v1 e nunca tinha sido implementada: dava para cadastrar a mesma placa duas vezes. `Create`/`UpdateVeiculoHandler` consultam `IVeiculoRepository.ExistePlacaAsync(empresaId, placa, ignorarId)` **depois** da normalização da RN09 e recusam com 422 `"Já existe um veículo com a placa X nesta empresa."` — o update ignora o próprio veículo, senão salvar sem mexer na placa falharia. A checagem não fecha a corrida entre dois cadastros simultâneos; quem fecha é o índice único `(EmpresaId, Placa)` (migration `PlacaUnicaPorEmpresa`, que substitui o índice simples de `EmpresaId`). Placa repetida entre empresas é permitida, como todo índice único do multi-tenant. ⚠️ A migration falha se o banco já tiver placa duplicada na mesma empresa — confira antes de aplicar em base com dado real.
- **Exclusão (RN08).** Veículo com rota associada não é excluído: 422 com *"Não é possível excluir um veículo com rotas associadas. Inative-o para tirá-lo das listas sem perder o histórico."* — `DeleteVeiculoHandler` consulta `IRotaRepository.ExisteComVeiculoAsync`, mesmo desenho de `DeleteTipoManutencaoHandler`. A rota guarda o histórico de quilometragem da frota e ficaria apontando para um registro inexistente. São **quatro** guardas hoje, na ordem rota → abastecimento → despesa → manutenção (§ 8.1 e § 8.3; a de manutenção entrou em 23/12/2026, antes a FK estourava em 500); a primeira que bater é a que responde.
- **A metade "motorista" da RN08 não se aplica ao modelo atual**: não há DELETE de motorista, e a FK `Restrict` de `Rota.CodigoMotorista` → `Usuario` já garante o mesmo efeito pelo banco. Usuário é desativado, nunca excluído.
- **Inativar (RN23, 23/12/2026).** `Veiculo.Ativo` (padrão `true`) tira das listas o carro vendido ou parado, sem perder o histórico. Muda pelo `PUT /veiculo/{id}`, como nos catálogos; ⚠️ o `PUT` sem `ativo` no corpo reativa, porque o padrão do request é `true`.
  - Veículo **em rota** não é inativado (422).
  - Inativo não recebe **rota, abastecimento nem manutenção** nova: `RegrasDeVeiculo.ExigirAtivo` → 422. Editar uma rota ou manutenção que já era dele é permitido, trocar outra para ele não.
  - **Despesa é aceita**, de propósito: multa e IPVA costumam chegar depois da venda.
  - As pendências de manutenção dele somem da listagem, do resumo e do dashboard, mas não são apagadas: aparecem ao filtrar por aquele veículo e voltam se ele for reativado. O filtro fica em `ManutencaoRepository`.
  - `GET /veiculo` devolve todos, com `ativo`; quem separa é o front, porque os filtros de histórico precisam dos inativos.
- **Capacidade do tanque (29/12/2026).** `Veiculo.CapacidadeTanque` (`int?`, 1 a 2.000 L) é opcional e só serve ao aviso da RN29. ⚠️ O `PUT` substitui o registro: corpo sem `capacidadeTanque` a apaga.
- **Ano do modelo (29/12/2026).** `Veiculo.Ano` (`int?`, de 1950 ao ano que vem) é opcional e aparece no dossiê; também é coluna opcional da importação. ⚠️ `PUT` sem `ano` o apaga.

### 5. Manutenção — a parte mais interessante do domínio
- Nasce **Pendente** com `QuilometragemPrevista`, `DataPrevista` ou as duas; vence no que vier primeiro. **O que é obrigatório sai do intervalo do tipo (RN24, 23/12/2026)**, em `VencimentoDaManutencao.Exigir`, aplicado no cadastro, na edição e na próxima ao concluir (422): só meses exige a data; só km exige o km; os dois exigem os dois; sem intervalo, ao menos um. Pendência antiga fora da regra continua válida e só é cobrada quando editada. ⚠️ Sem km, `KmRestantes` é nulo **mesmo pendente**: use o `Status` para saber se está pendente.
- **"Atrasada" não existe no banco.** É derivada na leitura em `ManutencaoMappings.cs:47`, comparando o previsto com o km atual do veículo — dispensa job de envelhecimento. O enum só tem `Pendente/Realizada/Cancelada`, persistido como texto.
- Bloqueia duplicata (mesmo veículo + tipo + km pendente; sem km, uma única pendente **também sem km** por tipo e veículo) e tipo inativo.
- **Concluir** (`ConcluirManutencaoHandler`) grava km/data/custo e aproveita para atualizar o odômetro do veículo — só para frente, nunca retrocede (`OdometroPelaManutencao`).
- **Corrigir a conclusão** (`PUT /manutencao/{id}/conclusao`, `CorrigirConclusaoHandler`, 23/12/2026) altera km, data, custo e observação de uma manutenção **já realizada**; qualquer outro status → 422. Reusa `ConcluirManutencaoRequest` e o validator dele. Veículo e tipo não mudam: errados, exclua e lance de novo. Corrigir o km para baixo não reduz o odômetro. ⚠️ A observação vazia **apaga** a atual, ao contrário da conclusão, onde preserva a do agendamento. Data no mesmo dia da gravada preserva a hora, porque a tela só edita o dia. Não há prazo para corrigir: mudar o custo de um mês antigo altera o total daquele mês, e a auditoria guarda o antes e o depois.
- **Agendar a próxima ao concluir (23/12/2026).** `ConcluirManutencaoRequest.Proxima` (`{quilometragemPrevista?, dataPrevista?}`, conforme a RN24) é opcional: nula ou ausente, só conclui. Quem calcula a sugestão é o front; o servidor valida e grava. A conclusão e a próxima vão num único `SaveChanges` (`IManutencaoRepository.ConcluirEAgendarAsync`): se a próxima não puder ser agendada (duplicada, tipo ou veículo inativo → 422), **nada é gravado**. São dois eventos de auditoria, `Concluiu` e `Criou`. O km da próxima tem de passar do realizado e a data, da execução; as duas podem já estar vencidas, para quem lança com atraso. O `PUT /conclusao` ignora o campo.
- **`GET /manutencao/ultima`** devolve km e data da execução de maior quilometragem daquele tipo no veículo, ou `null` se nunca foi feita. Alimenta a sugestão do agendamento, que o front calcula: última + intervalo, ou o próximo múltiplo do intervalo no odômetro.
- **Lançamento em lote (RN28, 23/12/2026).** A mesma manutenção em até 200 veículos (`RegrasDeLote.LimiteDeVeiculos`). **Não existe entidade "lote"**: cada item vira uma `Manutencao` comum, e por isso alertas, custos e exportação não mudaram. Tudo vai num único `SaveChanges` (`IManutencaoRepository.GravarLoteAsync`): um item recusado derruba o lote, e a mensagem do 422 começa pela placa.
  - **`POST /manutencao/lote`** agenda: prazo e observação comuns, km por veículo, com a RN24 e a checagem de duplicada em cada um.
  - **`POST /manutencao/lote/realizadas`** registra o que já foi feito, inclusive em data passada. Item com `ManutencaoId` **conclui** aquela pendente; sem ele, a manutenção **nasce realizada**, sem km previsto nem prazo. `ValorTotal` é o total da nota, e `RegrasDeLote.DividirNota` o reparte em partes iguais, com os centavos que sobram nos primeiros veículos. `Proxima` por item agenda a seguinte. O odômetro só avança.
  - **`GET /manutencao/lote/previa`** traz, por veículo ativo, a última execução do tipo e as pendentes dele, da mais urgente para a menos: uma consulta no lugar de um `/ultima` por veículo.
  - ⚠️ `GravarLoteAsync` recebe só as manutenções **novas**. As concluídas e os veículos são gravados porque `ListarPorIdsAsync` os devolve **rastreados**: não ponha `AsNoTracking` ali.
  - A auditoria registra um evento por manutenção, com "em lote" na descrição.
- **`TipoManutencao.IntervaloMeses`** (1 a 120, opcional) vive ao lado de `IntervaloKm`. Nenhum dos dois agenda nada sozinho: são a base da sugestão e definem o que o agendamento exige (RN24). Um tipo só com meses, como bateria, não pede km.
- **Resumo semanal por e-mail (RN25, 23/12/2026, [ADR-016](../wiki/ADR-016-Resumo-semanal-por-email.md)).** `ResumoSemanalWorker` (`src/Api/Services`) é um `BackgroundService` que acorda a cada 15 minutos e só age na segunda, das 7h em diante. Quem decide o conteúdo é `ResumoSemanalService`, que **não usa `ICurrentUserService`**: percorre `ListarAtivasAsync` e passa o `empresaId` de cada empresa. O texto sai de `EmailDoResumoSemanal` (até 10 urgentes, sem custo nem motorista, e os documentos **só em contagem por tipo**, com `HtmlEncode` em tudo que foi digitado).
  - **Não duplicar vale mais que não faltar.** `ReservarAsync` grava usuário + segunda-feira com `ON CONFLICT DO NOTHING` antes de enviar. Só `EmailRecusadoException` (o Resend respondeu erro) libera a reserva para o próximo ciclo; timeout não, porque o e-mail pode ter saído.
  - Sem pendência, a semana também é reservada: o que atrasar na segunda à tarde fica para a semana seguinte.
  - API fora do ar a segunda inteira = semana sem resumo. Não há envio retroativo na terça.
  - Erro numa empresa não para as outras, e nenhuma exceção escapa do worker: derrubaria a API.
  - ⚠️ A cota do Resend (100 por dia no plano gratuito) é **a mesma** dos convites e da redefinição de senha.
  - Para ver em desenvolvimento, suba com `--ResumoSemanal:Habilitado=true` numa segunda-feira; sem `Resend:ApiKey`, o texto sai no log.
- Excluir um tipo em uso é proibido (422, "inative-o"): apagar levaria o histórico junto.

### 6. Rota — ciclo de hodômetro (RN10)

A rota tem `KmInicial` (obrigatório na abertura), `KmFinal` e `KmPercorrido` (nulos até o encerramento).

- **Abrir** (`POST /rota`): `KmInicial` **não pode ser menor** que o odômetro atual do veículo → 422 com o valor atual na mensagem. Se for **maior**, o veículo já é atualizado na abertura — rodou fora do sistema, o número mais recente vence. Veículo ou motorista já em rota → 422 (RN22).
- **Encerrar** (`POST /rota/{id}/encerrar`, corpo `{ kmFinal, dataFim? }` — `dataFim` omitida vira agora): grava `KmFinal`, `DataFim`, `KmPercorrido = KmFinal - KmInicial`, `Ativo = false`, e avança o odômetro do veículo **só para frente** (mesma política da conclusão de manutenção). Quatro recusas em 422: rota já encerrada, `KmFinal` < `KmInicial`, `DataFim` < `DataInicio` (RN06) e — via 404 — rota de outra empresa.
- **`KmPercorrido` é persistido, não derivado.** Contraste deliberado com `atrasada`: é fato histórico da rota, não muda depois de gravado e não depende do estado atual do veículo. `atrasada` é derivado justamente porque depende do odômetro corrente.
- **Encerrar é a única transição de estado.** `Ativo` e `DataFim` saíram de `CreateRotaRequest` e `UpdateRotaRequest`: sem isso dava para "encerrar" uma rota pelo PUT sem calcular km nem tocar no odômetro. A `RotaResponse` continua expondo os dois.
- **Início e fim têm hora desde 23/12/2026 (MEL-07).** Antes as telas mandavam só o dia, gravado como 00:00. Por isso **00:00 significa "só o dia"**: fim à 00:00 vale até o fim daquele dia e não contradiz um início com hora na mesma data (`RegrasDeRota.ExigirFimDepoisDoInicio`, usado no encerramento e no `PUT` de rota encerrada).
- **Quem estava com o veículo (RN26)**: `GET /rota/condutor?veiculoId=&momento=`, só gestão, para identificar o condutor de uma multa. `Confirmado` = uma única rota cobre o momento com certeza; `Possivel` = mais de uma, ou a hora falta justamente no dia consultado (`RegrasDeRota.CobreComCerteza`); `SemRegistro` = nenhuma, e a resposta traz a rota `anterior` e a `seguinte` do veículo. Viagem de vários dias sem hora confirma nos dias do meio. Rota ainda aberta cobre até agora. Rota inativa sem data de fim não entra. Momento no futuro → 400; veículo de outra empresa → 422.
- **Km sem rota (RN31, 29/12/2026)**: `GET /rota/intervalos` compara o km inicial de cada rota com o maior km final anterior do mesmo veículo (`IntervalosSemRota.Calcular`) e devolve o que passa de `ToleranciaKm` (10). Nada é gravado: a lista sai na leitura, ordenada por km.
  - O trecho **depois da última rota** (o odômetro avançou por abastecimento, manutenção ou edição, sem rota aberta) também entra, só de veículo ativo, com `Seguinte` nula.
  - `PUT /rota/{id}/intervalo` (`{ explicacao }`, até 200) grava na rota **seguinte** ao intervalo: `ExplicacaoKmSemRota` e `KmSemRotaExplicado`. Se o km do intervalo mudar depois, os números deixam de bater e ele volta a conferir. Por isso o trecho final só pode ser explicado quando a próxima rota abrir.
  - Os explicados continuam na resposta, com `Explicacao` preenchida. Rota sem intervalo → 422; de outra empresa → 404.
  - **Limite conhecido:** quem abre a rota copiando o último km registrado esconde o uso. Foi o que tirou a sugestão de km das telas (`contexto-web.md` §5.4).
- **Por que isso importa:** era o elo que faltava. Rodar rota é diário, concluir manutenção é eventual — sem o encerramento alimentando o odômetro, `atrasada` e `kmRestantes` das manutenções nunca acendiam.

### 6.1 Rota — traçado pela Google Routes API (08/09/2026)

`POST /rota/calcular` recebe `{latitudeOrigem, longitudeOrigem, latitudeDestino, longitudeDestino}`
e devolve `{distanciaMetros, duracaoEstimadaSegundos, polylineCodificada}`. **Não persiste nada**:
é a consulta que antecede o cadastro da rota. Aberto a **qualquer autenticado**, em simetria com
`POST /rota` — quem abre rota precisa da estimativa para preenchê-la. O corpo carrega só
coordenadas; a empresa vem da claim, como em todo o resto.

**Seis coisas que decidem o comportamento:**

**1. O cliente não lança — devolve resultado.** `GoogleRoutesClient` (Infrastructure) captura
timeout, falha de rede, status não-2xx e JSON inesperado, e converte cada um em
`ResultadoCalculoRota.Falha(motivo)`. Quem traduz isso para o usuário é o handler, com um
`InvalidOperationException` de texto genérico → **422**. O motivo técnico (status HTTP da Google,
timeout) fica **só no log**: `CalcularRotaHandlerTests` tem um teste que prova que ele não vaza
na mensagem. Um terceiro fora do ar não pode virar 500 nosso.

**2. A máscara de campos é decisão de custo, não de payload.** O header `X-Goog-FieldMask` pede
exatamente `routes.duration,routes.distanceMeters,routes.polyline.encodedPolyline`, e o corpo
manda `routingPreference: TRAFFIC_UNAWARE`. Os dois juntos mantêm a chamada na faixa de SKU mais
barata da Google — **campo a mais ou trânsito ao vivo mudam o preço**. Não amplie sem conferir.

**3. Timeout de 10 s, contra os 100 s padrão do `HttpClient`.** Registrado em
`AddHttpClient<IGoogleRoutesClient, GoogleRoutesClient>` no `InfrastructureExtensions`.

**4. `200` com `routes` vazio é resposta normal**, não erro: é o que a Google devolve quando não
há trajeto entre os pontos. Vira falha tratável com mensagem própria.

**5. `duration` vem como Duration do protobuf em texto** (`"1234s"`, com fração possível), não
como número — é parseada e arredondada para segundo inteiro.

**6. A chamada é auditada** (`Rota` + `Calculou`) — ver §9.

**Os campos na entidade** (migration `TracadoDeRotaGoogleRoutes`) ficam prontos para persistir o
traçado escolhido: `EnderecoPartida`/`LatitudePartida`/`LongitudePartida`, o trio equivalente de
chegada, `DistanciaMetros`, `DuracaoEstimadaSegundos`, `PolylineCodificada` e `DataCalculoRota`.

⚠️ **`DataCalculoRota` é o discriminador do bloco.** Distância, duração e coordenadas são
não-anuláveis, então as rotas anteriores à migration ficaram com `0` — indistinguível de uma
distância real de zero. Nenhuma leitura pode olhar esses campos sem antes checar se a data está
preenchida.

**`EnderecoPartida`/`EnderecoChegada` SUBSTITUÍRAM `Origem`/`Destino` (08/09/2026).** A dívida dos
dois pares de endereço convivendo durou um dia: a migration `EnderecoDeRotaSubstituiOrigemDestino`
derruba as colunas antigas, e o par novo é a única fonte de verdade — em toda a API, nas duas telas
de rota e no `RotaDescricao` do abastecimento. `POST /rota/calcular` continua não gravando em
nenhum dos dois: ele é consulta.

⚠️ **A migration copia antes de derrubar.** `Up` roda
`UPDATE "Rota" SET "EnderecoPartida" = "Origem" WHERE "EnderecoPartida" = ''` (e o par de chegada)
antes dos dois `DROP COLUMN`. Sem isso o drop apagaria o endereço de toda rota anterior à
integração — a `TracadoDeRotaGoogleRoutes` criou as colunas novas com default `''`, então **toda**
linha existente chega vazia. O `WHERE` deixa a operação idempotente e preserva o endereço que já
tiver vindo do Places. O `Down` recria as colunas e devolve os valores truncados em 100/150, que é
o tamanho que elas tinham.

**O traçado entra pelo request, e não é recalculado no servidor (09/09/2026).**
`CreateRotaRequest`/`UpdateRotaRequest` carregam `DistanciaMetros`, `DuracaoEstimadaSegundos` e
`PolylineCodificada` (todos opcionais). O front já pagou por `POST /rota/calcular` ao montar o
formulário; recalcular no salvamento seria **uma segunda chamada cobrada pelo mesmo trajeto**.
Aceitar o número do cliente é seguro aqui porque **não é dado financeiro**: o R$/km sai de
`KmPercorrido`, apurado do odômetro no encerramento, nunca daqui.

⚠️ **A contrapartida de confiar no cliente é uma trava de plausibilidade (14/09/2026).**
`RegrasDeTrajeto` (`Application/Common`) calcula a velocidade média implícita
(`metros × 3,6 ÷ segundos`) quando distância **e** duração vêm juntas, e recusa fora de
**5–180 km/h** — o piso pega duração absurda para a distância, o teto pega distância inflada.
Limites folgados de propósito: a checagem existe para barrar valor forjado ou corrompido, não
para auditar o Google. A regra **não dispara** com o par incompleto nem com distância zerada
(zero é o valor de "sem traçado"), e distância com duração zero é recusada como velocidade
infinita. É um `IRequestComTrajeto` + `AplicarRegrasDeTrajeto`, no mesmo arranjo de
`IRequestPaginado`/`AplicarRegrasDePaginacao` — as regras do bloco viviam duplicadas no create
e no update. ⚠️ Os campos usam **`OverridePropertyName`**, e não `WithName`: o controller monta
o erro a partir de `ValidationFailure.PropertyName`, e sem isso o usuário lê
"DuracaoEstimadaSegundos: ..." na tela.

A mesma classe limita a **polyline** a `TamanhoMaximoPolyline` = **250.000** caracteres
(28/09/2026). O teto original, de 20.000, contradizia a coluna `text` sem `HasMaxLength`
e recusava viagem legítima: os traçados reais medem 32–35 caracteres por km, então ele
barrava a partir de ~570 km (Joinville → Brasília, 1.504 km, gera ~52 mil). O número atual
cobre 5.000 km a 50 caracteres/km. Continua sendo trava contra payload abusivo, não contra
viagem longa: ao revê-lo, meça o traçado de uma rota real antes de mexer.

⚠️ **`DataCalculoRota` não entra no request — quem a carimba é o handler**, e só quando
`DistanciaMetros` de fato chega. É o que mantém o discriminador sob controle do servidor.
⚠️ **No update, traçado só é sobrescrito quando `DistanciaMetros` vem no corpo**: uma edição que
mexe só no motorista não pode apagar o trajeto já calculado. `RotaHandlersTests` cobre os três
casos (sem traçado, com traçado, e a edição que não apaga).

**As coordenadas são opcionais no request, os endereços não.** `CreateRotaRequest` e
`UpdateRotaRequest` carregam `decimal?` para as quatro coordenadas: exigi-las obrigaria a digitar
latitude e longitude à mão enquanto o autocomplete do Places não existe na tela. Ausentes, a rota
grava `0` e `DataCalculoRota` fica nula. ⚠️ **No update, coordenada só é sobrescrita quando os dois
valores do par vêm no corpo** — senão uma edição de texto apagaria o traçado já calculado.

As faixas de latitude/longitude vivem em `RegrasDeCoordenada` (`Application/Common`), no molde do
`AplicarRegrasDePaginacao`: três validators as aplicam (create, update e o cálculo), e repetir os
limites em cada um os faria divergir na próxima mudança.

### 7. Rota vista pelo motorista

`GET /rota/minhas` é endpoint dedicado, e não um filtro no `GET /rota`, justamente para não haver um mesmo endpoint com dois comportamentos por role — é impossível vazar a lista da frota por engano. Ele não recebe parâmetro nenhum: o motorista é o usuário do token.

Abrir e encerrar são os mesmos endpoints da gestão, com a diferença aplicada no handler (ver § Isolamento multi-tenant): o `CodigoMotorista` do corpo é ignorado, e encerrar rota alheia é 404. `CreateRotaValidator` recebe `ICurrentUserService` e dispensa o `CodigoMotorista` para essa role — exigir um campo que o handler ignora seria pedir um dado inútil.

Editar (`PUT`) e excluir continuam fora do alcance dele: correção de rota é da gestão.

**Motorista rebaixado:** as rotas dele continuam apontando para o usuário (a FK é `Restrict`), mas ele some de `GET /motorista`, que lista só quem tem a role. Para que a rota continue identificável, `RotaResponse` traz **`NomeMotorista` desnormalizado** — mesma técnica de `veiculoNome`/`veiculoPlaca` em `ManutencaoResponse`. O repositório carrega por `Include(r => r.Motorista)`; nos handlers de create/update a navegação não vem preenchida (ou aponta para o dono anterior), então eles atribuem o nome à mão.

### 7.1 Filtro de período na manutenção

**`GET /manutencao/resumo`** (gestão) conta as pendentes **atrasadas** e **vencendo** e devolve as mais urgentes (`Urgentes`, no máximo `RegrasDeManutencao.LimiteUrgentes` = 10: atrasadas primeiro, depois vencendo, cada grupo pelo que está mais perto de vencer). Como `Atrasada`, `KmRestantes` e `DiasRestantes` só existem depois do `ToResponse()` — que compara com o odômetro e a data de hoje —, não há coluna para filtrar no banco: `ListarPendentesAsync` traz todas as pendentes da empresa (conjunto limitado pela frota, sem paginação) e a contagem é feita em memória. "Vencendo" é `!Atrasada` e, desde 23/12/2026, **o que vier primeiro**: `KmRestantes <= FaixaAvisoKm` (500) ou `DiasRestantes <= FaixaAvisoDias` (15), em `RegrasDeManutencao` — os mesmos cortes de `FAIXA_AVISO` e `FAIXA_AVISO_DIAS` do front, que continua decidindo a tag na listagem. ⚠️ Mexeu numa, mexa na outra.

**Ordem de urgência** (`ManutencaoMappings.OrdenarPorUrgencia`, usada no resumo e na exportação): situação e, dentro dela, a menor fração da faixa de aviso — `min(KmRestantes / 500, DiasRestantes / 15)`. É o que permite comparar "faltam 250 km" com "vence amanhã". Ordenar só por km deixava a que vence amanhã, com 8.000 km de folga, abaixo de uma em dia.

`GET /manutencao?de=&ate=` recorta pela **data relevante do status**, não por um campo fixo: uma pendência é situada pela `DataPrevista`, uma manutenção feita pela `DataRealizacao`. Escolher uma só das duas deixaria metade da tela fora do filtro — só pendências ou só concluídas.

No repositório as duas pernas do OR são escritas explicitamente, em vez de um ternário, porque `Status` tem conversão para texto e a comparação simples é a que o EF traduz sem surpresa.

Duas consequências assumidas: `ate` é **inclusivo** (estende até o fim do dia), e **pendência agendada só por km, sem `DataPrevista`, não aparece enquanto houver período** — ela não está em data nenhuma. A tela avisa isso quando o filtro está ativo. Intervalo invertido é `InvalidOperationException` → 422, não lista vazia silenciosa.

### 8. Encerrar rota alimenta a ficha do veículo

Além do odômetro, o encerramento grava `Veiculo.UltimoMotorista` e `Veiculo.DataUltimaViagem` — que antes **só eram preenchidos à mão** pelo CRUD de veículo, apesar de a documentação afirmar o contrário. Os três campos seguem a mesma política de "só avança": encerrar hoje uma rota de mês passado não reescreve a ficha com dado velho (`AtualizarVeiculoAsync` compara `DataUltimaViagem` antes de gravar). O odômetro é independente da data — ele avança sempre que o km final for maior.

### 8.1 Abastecimento — o gasto com combustível

**O apontamento virou fiscal (03/09/2026).** A versão anterior era deliberadamente curta — veículo, motorista, valor, data e observação — apostando que precisão não se paga no posto. A aposta foi revista com o stakeholder: sem litros nem odômetro, **km/l e R$/l eram impossíveis de apurar**, e é justamente o que a gestão de frota precisa medir. O contrato hoje acrescenta **combustível, posto, litros, valor do litro, odômetro e nota fiscal** (todos obrigatórios) mais **frentista** (opcional, porque autoatendimento não tem um).

**O valor total não entra no request — ele é derivado.** `Valor` é `Math.Round(litros × valorLitro, 2, MidpointRounding.AwayFromZero)`, calculado por `AbastecimentoMappings.CalcularValor` e **recalculado em toda escrita**. O `CreateAbastecimentoRequest` nem carrega o campo. A tela mostra o total num input `readOnly`, mas ele é só espelho: o servidor é a autoridade, e é isso que impede o resumo de custos de divergir do apontamento por payload manipulado ou bug de front.

**O abastecimento passou a mexer no odômetro.** São agora **três** os fluxos que o avançam — abertura/encerramento de rota, conclusão de manutenção (e a correção dela) e lançamento/correção de abastecimento — e os três seguem a mesma política: comparam antes de gravar e **nunca retrocedem**. Um lançamento retroativo com km menor é aceito e não reescreve a ficha. Excluir o abastecimento também não devolve o odômetro: o carro rodou de verdade. O avanço entra no diff da auditoria como `Odômetro do veículo {placa}`, no mesmo formato de `ConcluirManutencaoHandler`.

**Dois catálogos novos sustentam o apontamento**, ambos no desenho de `TipoDespesa` (nome único por empresa, `Ativo` em vez de exclusão, 422 pedindo para inativar quando em uso):

| Catálogo | Campos | Seed |
|---|---|---|
| `TipoCombustivel` | `Nome` | `TiposCombustivelPadrao` — 7 itens, via `BackofficeService` (empresa nova) e `INSERT` no `Up` da migration (empresas existentes) |
| `Posto` | `Nome`, `Cnpj?`, `Cidade?` | **nenhum** — rede credenciada não tem padrão, cada empresa cadastra a sua |

⚠️ **Os dois controllers têm `[Authorize]` na classe, não `Roles.Gestao`.** É a diferença em relação a `TipoDespesaController`: o motorista lança abastecimento e precisa **ler** os dois catálogos para preencher o formulário. Como os atributos de classe e de ação se combinam por **E**, `Roles.Gestao` na classe barraria também o `GET`. A escrita fica nas ações — `Admin,Supervisor` para POST/PUT **e para DELETE**.

Item inativo do catálogo continua nomeando o passado mas **não recebe lançamento novo**: `Create`/`UpdateAbastecimentoHandler` resolvem combustível e posto por `GetByIdAsync(id, empresaId)` — id de outra empresa "não existe" — e recusam com 422 quando `Ativo` é falso.

**Duas pessoas por lançamento, e elas podem ser diferentes:**

| Coluna | Significado |
|---|---|
| `MotoristaId` | **de quem é o gasto** — é o segundo eixo de isolamento e o eixo do relatório por pessoa |
| `UsuarioId` | **quem digitou** — vem sempre do token; a gestão lança em nome do motorista |

A gestão escolhe o motorista, e ele é **obrigatório**: sem ele o handler recusa com 422 `"Informe o motorista do abastecimento."`. O id é resolvido por `IUsuarioRepository.GetMotoristaByIdAsync(id, empresaId)`, que filtra **empresa e role** — usuário de outra empresa ou que não é motorista cai no mesmo `"Motorista {id} não encontrado."`.

**Segundo eixo, como em `/rota/minhas`:** a role `Motorista` vê e corrige só o que é dela — **inclusive o que a gestão lançou para ela**, já que o recorte é por `MotoristaId` e não por quem digitou. O recorte sai do token dentro do handler (`GetAllAbastecimentosHandler`), nunca de parâmetro do cliente: um `motoristaId` na query string é sobrescrito para a role Motorista, e serve só à gestão. Lançamento de outro motorista devolve `null` → **404**, não 403.

**No create, para a role Motorista, o `MotoristaId` do corpo é ignorado** em favor do usuário do token — mesma lógica do `CreateRotaHandler`: o cliente não escolhe de quem é o registro.

**Trava de veículo por rota aberta (RN11).** `CreateAbastecimentoHandler.ResolverRotaAsync` busca a rota aberta do motorista (`Ativo && DataFim is null` sobre `GetAllByMotoristaAsync` — "ativa" não é estado persistido, é essa derivação) e:

- **motorista com rota aberta em outro veículo** → 422 `"Você está em rota com outro veículo. Lance o abastecimento no veículo da sua rota aberta."` A trava vale só para quem está dirigindo; a gestão pode lançar por ele em qualquer veículo (troca, apoio).
- **veículo bate com o da rota aberta** (motorista ou gestão) → `RotaId` vinculado.
- **sem rota aberta** → `RotaId` nulo e qualquer veículo da empresa é aceito.

`RotaId` **saiu do contrato de entrada**: é sempre derivado no servidor. A FK continua `SetNull` — excluir a rota não pode levar junto o gasto, que aconteceu de verdade.

Escrita é aberta a **todos os papéis** (quem abastece na estrada é o motorista, no pátio é o operador); exclusão é de Admin e Supervisor, como no resto. Veículo, motorista e rota não entram no `PUT` — todo o resto do apontamento entra: trocar qualquer um dos três reatribuiria o gasto. Nesse caso, exclua e lance de novo.

**Avisos de abastecimento fora do padrão (RN29, 29/12/2026).** `RegrasDeConsumo.Avaliar` recebe os abastecimentos de um ou mais veículos e devolve os avisos de cada um. **Nunca bloqueia**: o lançamento é aceito e a gestão confere depois. Os limites são constantes, iguais para todas as empresas:

| Aviso | Quando |
|---|---|
| Não cabe no tanque | litros acima da capacidade + 5%; sem capacidade cadastrada, não avisa |
| Odômetro fora de ordem | menor que o de um dia anterior ou maior que o de um dia seguinte |
| Salto de odômetro | mais de 1.500 km por dia desde o abastecimento anterior |
| Consumo fora do habitual | km/l mais de 30% distante da mediana dos últimos 10 trechos do veículo, com no mínimo 5 |

- O odômetro fora de ordem suprime o salto e o consumo do mesmo lançamento: sai só o aviso da causa.
- **Calculados na leitura, sem coluna.** Lançamento retroativo, correção de um vizinho ou mudança da capacidade reavaliam tudo sozinhos. Só `Abastecimento.ConferidoEm` é gravado.
- `GET /abastecimento/conferencia` avalia o que está sendo digitado, para **todos os papéis**, sobre o histórico inteiro do veículo; devolve só os textos. `ignorarId` tira da conta o lançamento em correção.
- Na listagem, `avisos` e o filtro `aConferir` são só da gestão: para o motorista vêm vazios e o filtro é ignorado. `aConferir` traz os que têm aviso e não foram conferidos, e vale também para o `/resumo` e a exportação.
- `POST /abastecimento/{id}/conferir` (Admin, Supervisor) grava `ConferidoEm`. **Corrigir o lançamento zera a marca**, porque o que foi conferido mudou.
- ⚠️ Falsos avisos conhecidos: tanque enchido pela metade, veículo flex que troca de combustível, e item que não é combustível (Arla). É por isso que o texto diz "confira", e não "erro".

**RN08 estendida:** veículo com abastecimento lançado não pode ser excluído (a FK é `Restrict`, então sem a guarda o usuário veria 500 em vez da explicação). A mesma guarda vale para os catálogos: `IAbastecimentoRepository.ExisteComTipoCombustivelAsync`/`ExisteComPostoAsync` sustentam o 422 dos dois `Delete*Handler`.

**A migration apagou os abastecimentos existentes.** `AbastecimentoDetalhadoECatalogos` faz `DELETE FROM "Abastecimento"` antes de criar as colunas obrigatórias: elas apontam para catálogos que ainda não existiam e não havia valor plausível para retroagir num lançamento antigo. A base só tinha dados de mock, e a decisão foi tomada junto ao stakeholder na virada.

### 8.2 Custos — a visão consolidada (01/09/2026)

O custo da frota nasceu espalhado em duas telas que não conversavam: `/abastecimentos` somava no cliente, `/manutencoes` nem isso. `GET /custo` e `GET /custo/resumo` unem as duas origens numa visão só, filtrável por veículo, motorista, origem e período.

**Não há tabela de custos, e isso é a decisão central.** O custo são duas colunas — `Abastecimento.Valor` (`numeric(10,2)`, NOT NULL) e `Manutencao.Custo` (`numeric(10,2)`, nulável, só na conclusão e na correção dela). Uma tabela de custos seria um **espelho**: o valor continua editável em `PUT /abastecimento/{id}` e em `PUT /manutencao/{id}/conclusao`, e o espelho precisaria de sincronia em create/update/delete/concluir — cada bug de sincronia virando número errado no relatório, em silêncio. A justificativa de performance também não existe neste volume. O desenho é um **read model**: as origens são unidas na leitura, e corrigir o valor na tela de origem já corrige o relatório.

O DTO carrega um discriminador `origem` desde o primeiro dia justamente para que uma origem nova entre sem mexer no contrato — ver **Evolução prevista** no fim desta seção.

**`ICustoRepository` é um repositório de read model**, e por isso atravessa três tabelas (`Abastecimento`, `Manutencao` e `Rota`). É exceção consciente ao "um repositório por agregado" do resto do projeto; nada nele escreve.

**O que conta como custo:**

| Origem | Fonte | Data | Categoria |
|---|---|---|---|
| `Abastecimento` | `Valor` (derivado de litros × R$/l) | `DataAbastecimento` | literal `"Combustível"` — **não** o nome do `TipoCombustivel`, para não estilhaçar o agrupamento da tela em Diesel S10/S500/Etanol |
| `Manutencao` | `Custo` — **só** com `Status == Realizada` e `Custo`/`DataRealizacao` preenchidos | `DataRealizacao` | nome do `TipoManutencao` |

**Três armadilhas do domínio que a API expõe explicitamente**, porque sem elas o número mente:

- **Manutenção não é atribuída a motorista.** Filtrar por `motoristaId` descarta a perna de manutenção inteira — deduzi-la pela rota do veículo seria um chute. O recorte impossível (`motoristaId` + `origem=Manutencao`) devolve lista vazia, não erro.
- **O recorte por motorista distorce o consumo.** Filtrar por `motoristaId` deixa só os abastecimentos daquela pessoa, mas o odômetro continua saltando os dos outros — o km passa a cobrir trechos que ela não abasteceu, e o km/l sai **superestimado**. A tela avisa; o número não é corrigível sem atribuir cada trecho a um motorista, o que o modelo não faz.
- **`Custo` é opcional ao concluir manutenção.** Concluída sem valor informado, ela fica fora de toda soma. Por isso ela é um dos pontos a conferir (§8.7): a tela avisa, para o total não mentir por omissão. O custo que faltou entra depois pela correção da conclusão (§5).
- **Rota aberta não tem `KmPercorrido`.** O período corrente subestima o km e, portanto, **superestima** o R$/km.

**Custo por km** sai de `Rota.KmPercorrido` das rotas **encerradas** no período, recortadas por `DataFim` (o momento em que a quilometragem foi apurada — mesmo critério do KPI do dashboard). É nulo quando o km é zero: sem denominador não existe métrica, e devolver zero afirmaria que a frota rodou de graça. A origem do custo é ignorada nessa soma — o km rodado é o mesmo, seja qual for o gasto dividido por ele.

O resumo por veículo inclui **veículo que rodou sem custo lançado**, com total zero. É o caso que mais merece ser visto (ninguém lançou o abastecimento), e mantê-lo faz as colunas fecharem com os totais gerais.

#### Consumo (km/l) — a segunda métrica derivada (03/09/2026)

Com litros e odômetro no apontamento, o resumo passou a servir também o **consumo médio**, no
método **tanque a tanque**: os litros de um abastecimento são os que repuseram o trecho
percorrido desde o anterior.

**O denominador é o odômetro do abastecimento, não `Rota.KmPercorrido`** — e é a única
escolha correta aqui: combustível é queimado dentro e fora de rota, e usar o km das rotas
encerradas subestimaria o consumo. A consequência é que a tela de custos mostra **dois "km"
diferentes**, e por isso o detalhe de cada KPI diz de onde o seu vem ("em rotas encerradas"
vs "pelo odômetro"). Não é inconsistência: são duas medidas de coisas diferentes.

**Os litros do primeiro abastecimento do período são descontados.** Eles pagaram o trecho
*anterior* a ele, e mantê-los infla o denominador — o km/l sairia sistematicamente baixo. Com
`n` abastecimentos há `n − 1` intervalos, e é sobre eles que a conta roda. Menos de dois
abastecimentos, ou odômetro que não avançou, devolve **nulo**: sem intervalo não existe
consumo, e zero afirmaria que o veículo rodou sem gastar.

**O total da frota soma km e litros antes de dividir**, uma vez só — média das médias faria
um veículo com dois abastecimentos pesar igual a um com trinta.

**`SomarConsumoPorVeiculoAsync` agrega em memória**, sobre uma projeção de cinco colunas. Não
é preguiça: descontar o primeiro abastecimento é window function, exatamente o que o EF não
traduz — a mesma lição que `TraducaoDeConsultaTests` guarda sobre a união das origens. O
conjunto é limitado pelo período do filtro. A ordenação é **por odômetro, não por data**:
lançamento retroativo é aceito pelo sistema, então a ordem cronológica não é a ordem da
estrada, e ordenar por data produziria km negativo.

**O filtro de `Origem` é ignorado**, como em `SomarKmPorVeiculoAsync` — o consumo do veículo é
o mesmo, esteja a tela recortada em manutenção ou não. Por isso o pivot do handler inclui no
resultado o veículo que tem consumo mas **nenhum custo no recorte**: sem isso a coluna de km/l
sumiria e deixaria de fechar com o total da frota.

**Três limitações conhecidas, e nenhuma delas é tratada no modelo:**

- **Abastecimento parcial.** O método pressupõe tanques comparáveis. Quem põe R$ 50 em vez de
  encher infla o km/l daquele lançamento e deflaciona o do seguinte. Não há flag de "tanque
  cheio" — a tela chama o número de estimativa por causa disto.
- **Não-combustível no catálogo.** ARLA 32 saiu de `TiposCombustivelPadrao` justamente por
  isso (é reagente, não combustível: um lançamento dele parte o trecho em dois e estraga o
  km/l do próximo), mas nada impede a empresa de cadastrar um à mão. Um booleano
  `EntraNoConsumo` no catálogo resolveria; foi avaliado e deixado de fora por ora.
- **Veículo flex ou a GNV.** Duas correntes de combustível no mesmo odômetro viram uma só, e
  a média mistura as duas. Mesma natureza do caso acima.

**A união é feita em memória, não com `Concat`.** A primeira implementação usava `UNION ALL`; o EF Core não traduz operação de conjunto depois de uma projeção com constantes — e a origem e a categoria são literais —, nem ordena por elas. `TraducaoDeConsultaTests` provou os dois erros contra o banco de verdade e é onde descobrir se um dia mudar. O custo disso é limitado e não é "trazer tudo": nenhuma linha além da `pagina × tamanhoPagina`-ésima de cada origem pode entrar na página pedida, então cada consulta lê no máximo isso — e o validator ainda limita a página a 100. Os agregados (`SomarPorVeiculoAsync`, `SomarPorMesAsync`) rodam **um `GroupBy` por tabela**, no banco; quem pivota as origens em colunas é o handler, onde a divisão do R$/km também mora — é lá que está o zero no denominador.

**A ordenação desempata por origem antes do id.** Ids de tabelas diferentes colidem; sem isso a ordem é instável e a paginação repete linhas entre páginas.

**Esta foi a primeira agregação servida pela API.** Até ela não havia um `Sum`/`GroupBy` em `apps/api/src` — todo KPI do dashboard era `reduce` sobre listas inteiras baixadas do servidor. Desde 28/09/2026 o dashboard consome este resumo três vezes (mês até hoje, o mesmo período do mês passado e os últimos 6 meses) e não soma nada no cliente.

**`Roles.Gestao` no controller** barra o Motorista na porta, e é por isso que os handlers **não** replicam a regra de `ManutencaoVisibilidade.SemCustoParaMotorista`. Se um dia a tela abrir para a role Motorista, o recorte tem que voltar para dentro dos handlers — um total de frota vazaria sem ele.

**Índice:** `(EmpresaId, DataRealizacao)` filtrado em `"DataRealizacao" IS NOT NULL` (migration `IndiceDeCustoPorPeriodo`). O índice que já existia em `Manutencao` não tem data, e pendência é a maioria das linhas.

#### Evolução prevista: despesas avulsas — **implementada em 01/09/2026**

Esta seção previa a entidade `Despesa` como próximo passo; ela existe desde 01/09/2026, na **§ 8.3** logo abaixo. O que o esboço acertou: `OrigemCusto` ganhou um valor, o repositório ganhou uma terceira perna, e **`LancamentoCustoResponse` não mudou** — a tela de custos absorveu a origem nova somando uma coluna, não sendo reescrita. É o que o discriminador comprou.

O esboço errou em três pontos, corrigidos na implementação e explicados na § 8.3: `RotaId` e `UsuarioId` não se sustentaram, e `VeiculoId` virou obrigatório.

### 8.3 Despesa — a terceira origem de custo (01/09/2026)

Custos que **não têm tela própria**: pedágio, multa, IPVA, seguro, licenciamento. Antes deles, o gasto ou era lançado como "observação" em outro registro ou simplesmente não entrava no sistema.

**Aqui a decisão de armazenamento se inverte em relação à § 8.2.** Abastecimento e manutenção têm tela própria, e por isso uma tabela de custos seria espelho — o argumento que sustenta o read model. `Despesa` não espelha nada: é a **fonte de verdade** de um lançamento que não existe em lugar nenhum. Por isso é entidade de escrita completa, com CRUD, validators, auditoria e tela.

O read model não sabe da diferença: as três origens entram como `LancamentoCusto` e o resto do sistema as trata igual.

**Modelo:**

```
TipoDespesa   Id, EmpresaId, Nome (100), Ativo, DataInclusao
              ExigeMotorista : bool  padrão false (RN21)
              índice único (EmpresaId, Nome) — gêmeo de TipoManutencao

Despesa       Id, EmpresaId
              VeiculoId     : int    OBRIGATÓRIO
              TipoDespesaId : int
              MotoristaId   : int?   nulo = não atribuível (IPVA, seguro); multa tem dono
              Valor         : decimal(10,2)
              DataDespesa   : DateTime
              DataOcorrencia: DateTime?  data e hora da infração (MEL-07); não é o dia do pagamento
              Observacao    : string? (500)
              DataInclusao
              índices (EmpresaId, VeiculoId, DataDespesa) e (EmpresaId, MotoristaId, DataDespesa)
              FKs todas Restrict — despesa é histórico financeiro, não some em cascata
```

**Os três desvios do esboço, e por quê:**

- **Sem `RotaId`.** No abastecimento ele é derivado da rota aberta *de quem está dirigindo*; com lançamento só pela gestão não existe esse gatilho, e nenhum consumidor o lê (o read model de custos ignora `RotaId`). Seria derivação sem leitor.
- **Sem `UsuarioId` ("quem lançou").** O abastecimento o carrega porque o **recorte** do motorista depende de separar dono de digitador. Aqui não há recorte, e a auditoria já registra o autor — a coluna seria duplicata do `LogAuditoria`.
- **`VeiculoId` obrigatório**, e não nulável para "custo da frota". IPVA, seguro e licenciamento já são por veículo na prática, então perde-se pouco; em troca, o resumo por veículo continua fechando com os totais e o R$/km funciona sem caso especial. Custo genuinamente da frota (taxa administrativa) ainda não tem lugar — quando tiver, volta a discussão da linha "Sem veículo".

**Diferença que importa no filtro por motorista:** despesa **tem** motorista quando é multa, então o recorte por pessoa a inclui (filtrada pela coluna); as sem dono ficam de fora. A manutenção continua sendo a **única** origem que some inteira nesse recorte. O aviso da tela de custos diz isso.

**Resolução de FK**, no molde de `CreateManutencaoHandler`: veículo, tipo e motorista passam por `GetByIdAsync(id, currentUser.EmpresaId)` antes de gravar — id de outra empresa "não existe" e cai em 422. O motorista usa `GetMotoristaByIdAsync`, que filtra empresa **e** role.

**Tipo inativo:** o create recusa (422 `O tipo "X" está inativo e não aceita lançamentos novos.`); o update só recusa quando o `TipoDespesaId` **muda** — senão corrigir o valor de uma despesa antiga quebraria por causa de um tipo aposentado depois do lançamento. Tipo em uso não é excluído, é inativado: some do seletor e continua nomeando o histórico.

**Motorista obrigatório por tipo (RN21, 22/12/2026).** `TipoDespesa.ExigeMotorista` decide: ligado, create e update recusam despesa sem motorista (422 `O tipo "X" exige um motorista.`, em `RegrasDeDespesa`). Fica no handler, e não no validator, porque depende do cadastro. Diferente do tipo inativo, o update cobra **mesmo sem trocar o tipo**: a pendência se resolve no próprio formulário. Ligar o campo não mexe no que já foi lançado. "Multa de trânsito" nasce ligada — em `TiposDespesaPadrao` para empresa nova e por um `UPDATE` na migration `TipoDespesaExigeMotorista` para as existentes.

**O `PUT` altera tudo**, inclusive veículo, tipo e motorista — divergência consciente do abastecimento, onde só valor/data/observação são editáveis. Lá a trava existe porque a troca reatribuiria um gasto sujeito a recorte por dono; aqui não há recorte, e a auditoria grava o diff campo a campo. Exigir "exclua e lance de novo" para corrigir um IPVA digitado no veículo errado seria atrito sem regra por trás.

**Papéis:**

| Ação | Quem |
|---|---|
| Ler e lançar despesa | Admin, Supervisor, Operador (`Roles.Gestao`) |
| Excluir despesa | Admin, Supervisor |
| Ler o catálogo | `Roles.Gestao` |
| Criar/editar/excluir tipo | Admin, Supervisor |

O Motorista recebe **403** em `/despesa` e `/tipodespesa`: o lançamento é administrativo e ele não vê valor de frota. Como em `/custo`, é isso que dispensa os handlers de replicar a regra de `ManutencaoVisibilidade.SemCustoParaMotorista`.

**RN08 ganhou a terceira guarda:** veículo com despesa lançada não é excluído (422). As FKs são `Restrict`, então sem a guarda o usuário veria 500 em vez da explicação. A ordem das guardas é rota → abastecimento → despesa → manutenção, e a primeira que bater é a que responde.

**Catálogo semeado em dois lugares.** `BackofficeService.SemearTiposDespesaAsync` cobre empresa nova, a partir de `TiposDespesaPadrao.Itens` (Pedágio, Multa de trânsito, IPVA, Licenciamento, Seguro, Lavagem, Estacionamento). As empresas que já existiam foram semeadas por um `INSERT` no `Up` da migration `DespesasAvulsas` — sem ele, todo cliente atual abriria a tela com o seletor de tipo vazio, sem conseguir lançar nada. ⚠️ **A lista está duplicada nos dois lugares de propósito**: migration é artefato histórico e não acompanha mudanças na constante. Acrescentar um item em `TiposDespesaPadrao` vale só para empresa nova.

**No read model de custos** (`CustoRepository`), a despesa é a terceira perna: `Categoria` sai de `TipoDespesa.Nome`, o período recorta por `DataDespesa`, e o desempate da ordenação (`Data` desc → `Origem` → `OrigemId` desc) agora separa **três** fontes de id colidente. `ResumoCustosResponse`, `CustoPorVeiculoResponse` e `CustoPorMesResponse` ganharam `TotalDespesa`.

### 8.4 Documentos — vencimentos da frota (RN27, 23/12/2026)

```
Documento     Id, EmpresaId
              Tipo           : Licenciamento | Seguro | Cnh | Outro   gravado como texto
              VeiculoId      : int?   exatamente um dos dois (CK_Documento_UmDono)
              MotoristaId    : int?
              Descricao      : string? (100)  obrigatória em "Outro", recusada na CNH
              DataVencimento : DateTime  só o dia
              DataInclusao
              únicos filtrados: um Licenciamento por veículo, uma Cnh por motorista
```

- **Renovar é trocar a data no mesmo registro** (`PUT`), e a auditoria guarda a anterior. Tipo e dono não mudam: lançado no lugar errado, exclui e cadastra de novo. Seguro pode se repetir (casco e carga, por exemplo).
- **A situação não é gravada**: `DocumentoMappings.Situacao` a calcula na leitura. `Vencido` só **depois** do dia do vencimento, em que o documento ainda vale — diferente da manutenção, que já conta como atrasada. `Vencendo` a até `RegrasDeDocumento.FaixaAvisoDias` (30). `SemAviso` para veículo inativo, usuário inativo ou que deixou de ser motorista.
- **CNH vencida não impede abrir rota**: o sistema só avisa. A validade é digitada, nunca calculada, porque a renovação pode ser automática para quem está no RNPC.
- **Da CNH se guarda só a validade** (minimização): sem número nem categoria. O titular a lê em `GET /usuario/perfil` (`ValidadeCnh`).
- **A lista vem inteira**, sem paginação: é limitada pela frota e pela equipe. `/documento/resumo` traz as contagens e os 5 mais urgentes para o dashboard.
- **RN08**: veículo com documento cadastrado não é excluído (422). É a quinta guarda, depois da manutenção.

### 8.5 Indicadores (RN32, RN34 a RN37, 29/12/2026)

Cinco consultas, uma por indicador, todas com `?ano=&mes=` (sem parâmetros, o mês corrente), só para a gestão. Cada uma devolve o resultado do mês, o do anterior, a meta e **os registros da conta**. Não há endpoint de painel: a tela lê os cinco. Tudo é calculado na leitura; só as metas são gravadas. **Sem dado o resultado é nulo, nunca zero.**

**Metas:** `Empresa.Metas` (`MetasDosIndicadores`, tipo complexo do EF em cinco colunas `Meta*` de `Empresa`), alteradas juntas por `PUT /indicador/metas` (só Admin, 1 a 100 cada). A auditoria registra só as que mudaram; sem mudança, nada é gravado.

| Indicador | Conta | Meta inicial |
|---|---|---|
| Km sem rota (RN34), `KmSemRota` | km sem explicação ÷ (km das rotas encerradas no mês + todos os intervalos dele). Usa os intervalos da RN31; o intervalo é do mês em que a rota **seguinte** abriu, e o trecho depois da última rota é do mês corrente | até 5% |
| Preço do combustível (RN35), `PrecoDoCombustivel` | valor pago acima do posto mais barato **usado no mês**, por combustível, ÷ o custo no mais barato. Preço médio ponderado pelos litros. Combustível de um posto só fica fora | até 3% |
| Uso da frota (RN36), `UsoDaFrota` | dias com rota ÷ dias de segunda a sexta, por veículo ativo. Feriado não é descontado; o mês corrente vai até ontem; rota aberta conta só o dia da abertura; o veículo conta desde o cadastro ou a primeira rota, o que vier antes | mínimo 70% |
| Custo por km (RN37), `CustoPorKm` | R$/km de três meses contra a média da categoria (custo somado ÷ km somado, com o próprio veículo dentro). Exige dois veículos com custo e km na categoria; o resultado é **quantos** passam do limite. Sem categoria fica fora e vira ponto a conferir (§8.7) | até 20% acima |

⚠️ Uso, km sem rota e custo por km olham os veículos ativos e as categorias **de hoje**: inativar ou recategorizar um veículo muda também os meses passados.

#### Manutenção no prazo (RN32)

- **Conta** (`ManutencaoNoPrazo.Medir`): feitas até o km **e** a data previstos, inclusive ÷ (feitas no mês + atrasadas no fim dele). Sem as atrasadas, deixar de fazer melhoraria o número. A regra de atraso é a mesma de `ManutencaoMappings.VenceuPor`, sem folga.
- **Fora da conta:** feita sem previsão (lote ou planilha), cancelada e pendente de veículo inativo (RN23).
- **Mês passado é reconstruído.** O odômetro não tem histórico, então `ListarOdometrosAteAsync` usa a maior leitura até o fim do mês entre rotas, abastecimentos e manutenções. Uma manutenção feita depois conta como atrasada no mês em que ainda estava vencida. No mês corrente vale o odômetro atual.
- **Limites:** a atrasada pesa em todo mês até ser feita; replanejar ou excluir uma pendente melhora o número, mas fica na auditoria; pendente só existe para o indicador a partir da `DataInclusao`.
- **Meta inicial:** 90%.

#### Rendimento por posto (RN40)

Campo `Rendimento` de `/indicador/combustivel`, sem meta nem comparação com o mês anterior. `RendimentoPorPosto.Medir` olha os **seis meses** até o escolhido.

- **O trecho é do posto do primeiro abastecimento**, de onde saiu o combustível: km até o seguinte ÷ litros do seguinte.
- **Cada veículo é comparado só com ele mesmo nos outros postos**, combustível por combustível. O km/l puro apontaria como pior o posto que atende os caminhões mais pesados.
- **Mínimo de 10 trechos dos dois lados.** Por veículo, vale o lado com menos trechos: 20 no posto contra 1 fora contam 1. Abaixo disso, `PoucosRegistros` e diferença nula.
- **Menos de 5% é `SemDiferenca`.** Os 10 trechos e os 5% são escolhas nossas, a rever com dados reais.
- **Fora da conta:** troca de combustível no trecho, abastecimento com aviso da RN29 em qualquer ponta (mesmo conferido) e posto que recebeu menos de meio tanque. Sem capacidade cadastrada, esta última não se aplica.
- **Limites:** trajeto e carga também mudam o consumo, e o sistema não sabe se o tanque foi enchido. O texto nunca fala em combustível adulterado. Queda de mais de 30% vira aviso da RN29 e sai daqui.

### 8.6 Categoria de veículo (RN33, 29/12/2026)

`CategoriaVeiculo` é um catálogo no molde de `TipoDespesa` (nome único por empresa, `Ativo`, 422 ao excluir em uso) e `Veiculo.CategoriaVeiculoId` é **opcional**. Existe para comparar veículos parecidos.

- **Seed:** `CategoriasVeiculoPadrao` (6 itens) na empresa nova e `INSERT` no `Up` da migration `CategoriaDeVeiculo` nas que já existiam.
- **Leitura só da gestão.** O motorista recebe o nome pronto em `VeiculoResponse.CategoriaNome`.
- **`CategoriaDoVeiculo.ResolverAsync`** confere a empresa (RN07) e recusa a inativa, salvo se o veículo já a tem.
- ⚠️ **`PUT /veiculo` sem `categoriaVeiculoId` a apaga**, como a capacidade do tanque.
- `GetByIdAsync` **não** faz `Include` da categoria: o `UpdateAsync` marcaria as duas entidades como alteradas. O nome vai por parâmetro no `ToResponse`.
- **Custos:** `categoriaVeiculoId` filtra a lista, o resumo e a exportação. Vale a categoria **atual** do veículo, também para o passado.
- **Planilha:** coluna opcional "Categoria" na aba Veículos e aba "Consulta de categorias" no modelo; nome desconhecido ou inativo é erro da linha.

### 8.7 Pontos a conferir (RN38, 29/12/2026)

Cada número da gestão diz o que o sistema sabe que falta nele. A regra fica só em `UseCases/Conferencia/PontosAConferir`; `GET /custo/conferencia` e o campo `PontosAConferir` dos cinco indicadores a usam. Cada ponto é `{tipo, quantidade, texto}`, com o texto pronto. Calculado na leitura, nada é gravado.

| Tipo | Quando aparece | Onde |
|---|---|---|
| `ManutencaoSemCusto` | concluída sem custo | custos, custo por km |
| `VeiculoSemAbastecimento` | rodou e não tem abastecimento lançado | custos, custo por km |
| `RotaAberta` | aberta **antes de hoje**: a de hoje é operação normal | custos, km sem rota, uso, custo por km |
| `KmSemRota` | intervalo da RN31 sem explicação | custos, custo por km |
| `AbastecimentoNaoConferido` | aviso da RN29 sem conferência | custos, combustível, custo por km |
| `PoucosAbastecimentos` | um só no período, fora do km/l | custos |
| `ManutencaoSemPrevisao` | feita sem km nem data prevista | manutenção no prazo |
| `CombustivelEmUmPosto` | sem outro posto para comparar | combustível |
| `VeiculoSemCategoria` | ativo e sem categoria | custo por km |

- **Não há nota nem percentual de confiança**, e lista vazia não garante o número completo: gasto que ninguém lançou não deixa sinal.
- **Com motorista no filtro de custos a lista é vazia:** a falta seria do recorte. Com origem no filtro, a falta de abastecimento não é acusada.
- **Endpoint próprio**, e não campo do resumo, porque o dashboard chama `/custo/resumo` várias vezes e não mostra os pontos.
- `semCusto=true` em `GET /manutencao` e na exportação lista só as concluídas sem custo. Para o motorista, que não vê custo, é ignorado.

### 8.8 Dossiê do veículo (RN39, 29/12/2026)

`GET /veiculo/{id}/dossie?interno=` reúne o histórico do veículo para revenda ou prestação de contas. Vale também para veículo inativo, que é o caso comum da venda. **O PDF é do navegador**: a API não gera arquivo.

- **O padrão é a versão para terceiros.** Custo e observação da manutenção só saem com `interno=true`; a observação é texto livre e pode citar pessoas. Nenhuma versão traz nome de motorista.
- **Totais de custo e pontos a conferir não estão aqui:** a versão interna os lê de `/custo/resumo` e `/custo/conferencia` com `veiculoId`.
- **Odômetro mês a mês** (`ListarOdometroPorMesAsync`): a maior leitura entre rotas, abastecimentos e manutenções, a mesma base de `ListarOdometrosAteAsync`. O período coberto é o da primeira à última leitura.
- **Atrasadas aparecem para terceiros e no inativo**, embora a RN23 as tire da fila: esconder seria enganar o comprador.
- **Documento vence no dia seguinte à data**, sem olhar se o veículo está ativo.

### 9. Auditoria — quem alterou o quê

Tabela `LogAuditoria`, **append-only**: só insert e select. Não existe endpoint de update nem de delete, nem para o Admin, e o repositório também não os expõe.

**Escopo.** Administração (usuário, convite) **e** domínio (veículo, rota, manutenção, tipo de manutenção). **Login/logout ficam de fora** de propósito: seria o maior volume da tabela e o menor valor — continuam só no Serilog.

**A exceção do vocabulário: `Rota` + `Calculou` (08/09/2026).** É a única linha da trilha que não
descreve mudança de estado nosso — registra uma **chamada cobrada** à Google Routes API, para que
exista de onde apurar custo por empresa. `EntidadeId` é nulo (a rota ainda não existe: o cálculo a
precede) e a descrição carrega as coordenadas e a distância. `EmpresaId`, autor e data/hora saem do
`AuditoriaService`, como em todo o resto.

⚠️ **Tensão conhecida, deixada em aberto de propósito.** Pelo mesmo argumento que mantém
login/logout fora da tabela — muito volume, pouco valor —, um cálculo por interação de mapa pode
inundar a trilha que o Admin lê em `/auditoria`. Se o volume incomodar, o caminho é mover a
apuração de custo para uma contagem própria (ou só para o Serilog) em vez de afinar o filtro da
tela. **Só o sucesso é registrado**: falha de rede não é chamada faturada — mas um `200` sem
trajeto **é** cobrado e hoje não entra, que é a lacuna conhecida da apuração.

**Como é capturado.** Explicitamente, no handler/serviço, via `IAuditoriaService.RegistrarAsync` chamado ao final do caminho feliz — 20 pontos, listados abaixo. Não é um interceptor do EF: o objetivo é registrar a **intenção de negócio** ("Encerrou a rota"), que um `UPDATE Rota` não expressa, e evitar o ruído de `RefreshTokenHash` mudando a cada login.

**Modelo.** `Entidade` + `Acao` (`EntidadesAuditadas` / `AcoesAuditoria`, em `Domain/Common`) são dois eixos de filtro com poucos valores distintos, no lugar de uma constante por evento. `Descricao` é uma frase pronta em português, montada no servidor. `Alteracoes` é o diff em JSON (`[{campo, de, para}]`), nulo em criação e exclusão.

Nome, e-mail e papel de quem agiu ficam **desnormalizados** na linha — o log é histórico e não pode mudar de sentido quando a pessoa é renomeada ou rebaixada. Saem das claims `name`/`email` do JWT, que já existiam: nenhuma ida a mais ao banco por operação auditada.

**Duas garantias de desenho:**

1. **Auditoria não derruba negócio.** `AuditoriaService` roda depois de o repositório já ter feito `SaveChangesAsync`, portanto fora daquela transação, e engole a exceção em log de erro. Perder uma linha de trilha é ruim; devolver 500 numa edição que já foi persistida é pior.
2. **Nada de segredo no diff.** Ele é montado à mão, campo a campo, por `AlteracoesBuilder` — chamado **antes** de a entidade ser mutada, já que os handlers a alteram in-place. Hash de senha, refresh token, token de reset e de convite nunca entram.

**Os 46 pontos de registro:**

| Origem | Entidade · Ação | Diff |
|---|---|---|
| `Create/Update/DeleteVeiculoHandler` | Veiculo · Criou/Atualizou/Excluiu | ✅ no update |
| `CreateRotaHandler` | Rota · Criou | ✅ quando a abertura avança o odômetro |
| `UpdateRotaHandler` | Rota · Atualizou | ✅ (motorista e veículo pelo nome, não pelo id) |
| `EncerrarRotaHandler` | Rota · Encerrou | ✅ km final + avanço do odômetro |
| `ExplicarIntervaloHandler` | Rota · Conferiu | — (a descrição leva km, placa e o texto) |
| `DeleteRotaHandler` | Rota · Excluiu | — |
| `Create/Update/DeleteManutencaoHandler` | Manutencao · Criou/Atualizou/Excluiu | ✅ no update |
| `ConcluirManutencaoHandler` | Manutencao · Concluiu | ✅ status, km, custo, odômetro |
| `AgendarLoteHandler` | Manutencao · Criou, uma por veículo | — |
| `RegistrarLoteRealizadoHandler` | Manutencao · Concluiu ou Criou, uma por veículo, mais Criou da próxima | ✅ status, km, custo, odômetro |
| `CorrigirConclusaoHandler` | Manutencao · Atualizou | ✅ km, data, custo, observação, odômetro — só o que mudou |
| `Create/Update/DeleteAbastecimentoHandler` | Abastecimento · Criou/Atualizou/Excluiu | ✅ no create (avanço do odômetro) e no update (combustível, posto, litros, R$/l, valor, odômetro, NF, frentista, data, observação) |
| `ConferirAbastecimentoHandler` | Abastecimento · Conferiu | — |
| `Create/Update/DeleteTipoManutencaoHandler` | TipoManutencao · Criou/Atualizou/Excluiu | ✅ no update |
| `Create/Update/DeleteDespesaHandler` | Despesa · Criou/Atualizou/Excluiu | ✅ no update (veículo, tipo e motorista pelo nome, não pelo id) |
| `Create/Update/DeleteDocumentoHandler` | Documento · Criou/Atualizou/Excluiu | ✅ no update (vencimento e descrição) |
| `Create/Update/DeleteTipoDespesaHandler` | TipoDespesa · Criou/Atualizou/Excluiu | ✅ no update |
| `Create/Update/DeleteCategoriaVeiculoHandler` | CategoriaVeiculo · Criou/Atualizou/Excluiu | ✅ no update |
| `Create/Update/DeleteTipoCombustivelHandler` | TipoCombustivel · Criou/Atualizou/Excluiu | ✅ no update |
| `Create/Update/DeletePostoHandler` | Posto · Criou/Atualizou/Excluiu | ✅ no update (nome, CNPJ, cidade, ativo) |
| `UsuarioService.AtualizarPerfilAsync` | Usuario · Atualizou | ✅ nome, CPF e nascimento — o ator é também o objeto |
| `AuthService.AlterarSenhaAsync` | Usuario · Atualizou | — (nunca o hash) — "Alterou a própria senha" |
| `UsuarioService.AlterarRoleAsync` | Usuario · AlterouPermissao | ✅ papel anterior → novo |
| `UsuarioService.DefinirAtivoAsync` | Usuario · Ativou/Desativou | — |
| `ConviteService.CriarParaEmpresaAsync` / `CancelarAsync` | Convite · Criou/Cancelou | — |
| `ConviteService.AceitarAsync` | Convite · Aceitou | — |
| `ImportarPlanilhaHandler` | Veiculo e Manutencao · Criou, uma por linha ("por planilha"); os convites registram pelo `ConviteService` | — |
| `AlterarMetaHandler` | Empresa · Atualizou | ✅ meta (%) |

Dois casos fogem do padrão:

- **Provisionamento pelo backoffice** chega em `CriarParaEmpresaAsync` com `criadoPorUsuarioId: null` — sem sessão, sem ator. Ali **não registra**; fica no Serilog. Vindo de `CriarAsync` (Admin logado), registra normal.
- **Aceite de convite** é anônimo e o usuário nasce na própria operação. Usa `RegistrarComoAsync(empresaId, ator, ...)`, que recebe o ator à mão — é o único evento em que o ator é também o objeto.

**Consulta.** `GET /auditoria` (Admin), via query CQRS `GetLogsAuditoriaQuery`, filtrando por entidade, ação, usuário e período. Três índices, um por consulta real: `(EmpresaId, DataHora)` para a listagem, `(EmpresaId, Entidade, EntidadeId)` para o histórico de um registro e `(EmpresaId, UsuarioId, DataHora)` para o de uma pessoa.

**Retenção: 12 meses**, contados a partir de `DataHora`. O prazo é um ciclo de auditoria anual — tempo suficiente para investigar qualquer incidente do exercício e curto o bastante para satisfazer o princípio da necessidade da LGPD (Art. 6º, III), que pesa aqui porque a linha guarda dado pessoal: nome, e-mail, papel **e IP de origem** do ator.

**A purga ainda não está implementada** — hoje nada apaga linha nenhuma. É trabalho futuro consciente, não esquecimento: a rotina cabe sem mexer no schema (`Id` é `long`, os três índices suportam o crescimento) e sem tocar no caráter append-only, porque expurgo por prazo é operação de manutenção, não endpoint. Até ela existir, a política está declarada e a limitação, registrada.

### Paginação — `ResultadoPaginado<T>`

**Seis endpoints paginam**: `/auditoria` e `/custo` desde sempre, e desde 04/09/2026 as quatro listas que crescem sem teto com o tempo — `/abastecimento`, `/despesa`, `/manutencao` e `/rota` (mais `/rota/minhas`). As demais (veículo, motorista, usuário, convite, catálogos) **continuam vindo inteiras de propósito**: são limitadas pelo tamanho da frota e da equipe, e paginá-las obrigaria a criar um endpoint de opções para cada seletor do front.

`ResultadoPaginado<T>` (`Domain/Common`) traz `Itens`, `Pagina`, `TamanhoPagina`, `Total` e `TotalPaginas`, e vai **dentro** de `ApiResponse<T>.Dados` — o envelope não muda: `ApiResponse<ResultadoPaginado<LogAuditoriaResponse>>`.

**A receita, ao paginar uma lista nova.** O request implementa `IRequestPaginado` (`Application/Common/RegrasDePaginacao.cs`) e o validator chama `this.AplicarRegrasDePaginacao()`, que impõe página > 0 e o teto de **100** por página num lugar só — sem ele, um `tamanhoPagina=999999` materializaria o histórico inteiro da empresa em memória. O filtro vira um record em `Domain/Common` (`FiltroAbastecimento`, `FiltroDespesa`, …) **sem `EmpresaId`**, que continua sendo parâmetro separado do repositório para que nenhum caminho consiga consultar sem escopo.

⚠️ **Ordenação total é requisito, não capricho.** `Skip`/`Take` sobre uma ordenação ambígua faz a página 2 repetir ou pular linhas que a 1 já mostrou — todos os repositórios paginados desempatam por `Id` no fim do `OrderBy`. `TraducaoDeConsultaTests.Consultar_DevePaginarSemRepetirNemPularLinhas` prova isso contra o Postgres de verdade, com todas as linhas na mesma data.

⚠️ **Recorte de segurança entra no filtro, não depois da consulta.** Em `/abastecimento` o handler sobrescreve `MotoristaId` com o `sub` do token **antes** de montar o `FiltroAbastecimento`; aplicado depois, o `COUNT` da paginação — e o `/resumo`, que sai do mesmo filtro — devolveriam ao motorista o volume da empresa inteira.

### Os agregados que a paginação exigiu

Com uma página só na mão, o front não consegue mais somar o que exibe. Três endpoints preenchem a lacuna, todos com **os mesmos filtros da listagem** e ignorando a paginação:

| Endpoint | Devolve | Serve |
|---|---|---|
| `GET /abastecimento/resumo` | `{quantidade, valorTotal}` | o rodapé "N lançamentos · Total: R$ X" — ⚠️ **obedece ao mesmo recorte de motorista** da listagem |
| `GET /despesa/resumo` | `{quantidade, valorTotal}` | idem, em `/despesas` |
| `GET /rota/resumo?de=&ate=` | `{quantidade, kmTotal}` | o KPI "Km rodado" do dashboard e o "Km rodado no mês" de `/minhas-rotas` (rotas **encerradas** no período, recorte por `DataFim`). ⚠️ Desde 28/09/2026 é **aberto a todos os papéis** e, para o Motorista, o handler passa o `UsuarioId` do token ao repositório — ele soma só as próprias rotas |

**Exportação (23/12/2026).** `GET /{custo|abastecimento|despesa|manutencao}/exportar` devolve um `.xlsx` com o **filtro inteiro**, ignorando a paginação, só para a gestão. É a única resposta de sucesso fora do envelope; erro continua em `ApiResponse`. Em manutenção há um filtro a mais, `situacao` (`Atrasada`/`Vencendo`/`EmDia`), aplicado em memória porque é derivado.

- Teto de 10.000 linhas (`RegrasDeExportacao.LimiteDeLinhas`): acima dele, 422 pedindo um período menor, em vez de planilha cortada em silêncio.
- `IGeradorDePlanilha` recebe as colunas (`ColunaPlanilha<T>`) e as linhas; `GeradorDePlanilha` escreve com `DocumentFormat.OpenXml`, em fluxo. Número e data saem com tipo de verdade; texto que começa com `=` continua texto. O porquê da biblioteca está no ADR-015.

**Importação (RN30, 29/12/2026).** O caminho inverso: baixar o modelo, preencher e enviar (`UseCases/Importacoes`). Só Admin e Supervisor.

- `POST /importacao/conferir` só lê e responde linha a linha (`Nova`, `Ignorada` ou `Erro`); `POST /importacao` recebe **o mesmo arquivo** e refaz a análise do zero. Nada fica guardado entre as duas, e o resultado da conferência nunca é aceito do cliente.
- `LayoutDaPlanilha` é a fonte das abas, das colunas e dos limites (2 MB, 1.000 linhas por aba, 50 convites); o modelo e a leitura saem dele. O modelo traz ainda "Leia antes" (primeira aba) "Consulta de tipos" e "Consulta de categorias", de guia cinza, que a importação ignora; as de preencher têm guia verde. ⚠️ O Excel não aceita `:` no nome da aba. `AnalisadorDaImportacao` reusa as regras de cada cadastro.
- **Uma linha com erro barra tudo.** Veículos e manutenções vão num único `SaveChanges` (`GravarImportacaoAsync`), com a auditoria por `RegistrarVariosAsync`. Placa, manutenção e e-mail que já existem são ignorados, então reimportar é seguro.
- Tipo de manutenção desconhecido, veículo inativo (RN23) e fórmula são erro. Manutenção feita acima do odômetro o avança, e a conferência avisa.
- **Motoristas viram convites depois da gravação**, um a um, com o resultado por linha. Para o Supervisor a aba é ignorada. Após 3 falhas seguidas de envio, os demais nem são tentados.

**Leitura do arquivo.** `LeitorDePlanilha` trata o `.xlsx` como hostil. ⚠️ Ele usa `ZipArchive` + `XmlReader` em fluxo, **não** o Open XML SDK: o SDK monta a árvore por recursão, e XML aninhado aos milhares estoura a pilha e derruba o processo. Não troque sem rodar `LeitorDePlanilhaTests`.

- Corpo de até 3 MB (`RequestSizeLimit`, 413) e arquivo de até 2 MB, com a assinatura de ZIP conferida; macro é recusada.
- Teto de 10 MB descompactados, contados **durante** a leitura, e não pelo tamanho que o arquivo declara. Só as partes necessárias são abertas.
- DTD proibido e `XmlResolver` nulo (XXE e expansão de entidades). Até 30 colunas, e 1.000 caracteres por célula.
- `importacao`, 10/min por IP. O arquivo fica só em memória.

Há ainda um quarto endpoint, que não é agregado mas nasceu do mesmo problema: **`GET /abastecimento/anterior?veiculoId=&odometro=&ignorarId=`** devolve o abastecimento de maior odômetro **abaixo** do informado — a referência da estimativa de km/l, que antes o front achava baixando o histórico inteiro do veículo. Ele enxerga o histórico **do veículo**, sem recorte por motorista (o consumo é do caminhão, não de quem dirigiu), e por isso a resposta carrega **só data e odômetro**: devolver valor ou nome transformaria a correção num vazamento de gasto alheio. É o que consertou o km/l inflado que o motorista via quando o abastecimento anterior daquele caminhão tinha sido lançado por outra pessoa.

## Endpoints

Base: `api/v1/{controller}` (versão também aceita via header `api-version` ou `?version=`).

| Método | Rota | Acesso |
|---|---|---|
| POST | `/auth/login`, `/esqueci-senha`, `/redefinir-senha` | anônimo, 10 req/min por IP |
| POST | `/auth/refresh` | anônimo, 30 req/min por IP |
| POST | `/auth/logout` | autenticado |
| POST | `/auth/alterar-senha` — confere a senha atual (errada → 422), grava a nova, rotaciona o refresh token (as outras sessões caem) e devolve cookies novos + `SessaoResponse` | **qualquer autenticado**, 10 req/min por IP |
| POST | `/backoffice/empresa` | `X-Backoffice-Key` |
| GET/POST/DELETE | `/convite`, `/convite/{id}` | Admin |
| POST | `/convite/consultar` — empresa, e-mail e papel do convite, sem consumi-lo | anônimo |
| POST | `/convite/aceitar` | anônimo |
| GET | `/usuario` · PUT `/usuario/{id}/role` · `/{id}/ativo` | Admin |
| GET/PUT | `/usuario/perfil` — o próprio cadastro (nome, CPF, nascimento, resumo semanal); alvo pelo `sub` do token | **qualquer autenticado** (inclui Motorista) |
| GET | `/auditoria?pagina=&tamanhoPagina=&entidade=&acao=&usuarioId=&de=&ate=` — paginado; somente leitura | Admin |
| GET | `/abastecimento?pagina=&tamanhoPagina=&…` · `/abastecimento/resumo` · `/abastecimento/anterior` — paginado | autenticado (recorte por motorista) |
| GET | `/abastecimento/conferencia?veiculoId=&odometro=&litros=&data=&ignorarId=` — avisos do que está sendo digitado (RN29) | autenticado |
| POST | `/abastecimento/{id}/conferir` — marca os avisos como conferidos | Admin, Supervisor |
| GET | `/despesa?pagina=&tamanhoPagina=&…` · `/despesa/resumo` — paginado | Admin, Supervisor, Operador |
| GET | `/manutencao?pagina=&tamanhoPagina=&…` — paginado | autenticado |
| GET | `/manutencao/resumo` — `{atrasadas, vencendo, urgentes}` para o bloco "Precisa de atenção" do dashboard | Admin, Supervisor, Operador |
| GET | `/manutencao/ultima?veiculoId=&tipoManutencaoId=` — última execução, ou `null` | Admin, Supervisor, Operador |
| GET | `/rota?pagina=&tamanhoPagina=&ativo=` · `/rota/minhas` — paginado | gestão / Motorista em `minhas` |
| GET | `/rota/resumo?de=&ate=` | qualquer autenticado — o Motorista recebe só o km das rotas dele |
| GET | `/rota/condutor?veiculoId=&momento=` — quem estava com o veículo (RN26) | Admin, Supervisor, Operador |
| GET | `/rota/intervalos` — km sem rota registrada (RN31) | Admin, Supervisor, Operador |
| PUT | `/rota/{id}/intervalo` — explica o intervalo anterior à rota | Admin, Supervisor |
| GET | `/documento` · `/documento/{id}` · `/documento/resumo` — `{vencidos, vencendo, urgentes}` | Admin, Supervisor, Operador |
| POST/PUT | `/documento` — cadastrar e renovar | Admin, Supervisor |
| GET | `/custo?pagina=&tamanhoPagina=&veiculoId=&categoriaVeiculoId=&motoristaId=&origem=&de=&ate=` — paginado; read model das duas origens, sem tabela própria | Admin, Supervisor, Operador |
| GET | `/custo/resumo?veiculoId=&categoriaVeiculoId=&motoristaId=&origem=&de=&ate=` — **a única agregação da API**: totais por origem, por veículo (com R$/km **e km/l**) e por mês | Admin, Supervisor, Operador |
| GET | `/indicador/manutencao?ano=&mes=` — manutenção no prazo no mês (RN32) | Admin, Supervisor, Operador |
| GET | `/indicador/km-sem-rota`, `/combustivel`, `/uso`, `/custo-por-km`, com `?ano=&mes=` (RN34 a RN37; o combustível traz também o rendimento por posto, RN40) | Admin, Supervisor, Operador |
| PUT | `/indicador/metas` — `{ manutencaoNoPrazo, kmSemRota, precoDoCombustivel, usoDaFrota, custoPorKm }`, de 1 a 100 | Admin |
| GET | `/veiculo/{id}/dossie?interno=` — histórico para o dossiê (RN39); custo e observação só com `interno=true` | Admin, Supervisor, Operador |
| GET | `/custo/conferencia` — o que falta nos números do resumo (RN38), com o mesmo filtro dele | Admin, Supervisor, Operador |
| GET | `/custo/exportar`, `/abastecimento/exportar`, `/despesa/exportar`, `/manutencao/exportar?…&situacao=` — `.xlsx` com o filtro inteiro (§ Exportação) | Admin, Supervisor, Operador |
| GET | `/importacao/modelo` — o `.xlsx` em branco, com os tipos de manutenção da empresa | Admin, Supervisor |
| POST | `/importacao/conferir`, `/importacao` — `{arquivo}` em base64; a primeira só confere, a segunda grava (§ Importação) | Admin, Supervisor (motoristas, só Admin) |
| GET | `/veiculo` (+ `/{id}`) | qualquer autenticado (**inclui Motorista**) — a resposta traz `emRota` derivado e `ativo` |
| GET | `/manutencao?veiculoId=&status=&de=&ate=&semCusto=` (+ `/{id}`) | qualquer autenticado (**inclui Motorista**, sem `custo`) |
| GET/POST/PUT | `/abastecimento?veiculoId=&motoristaId=&de=&ate=&aConferir=` (+ `/{id}`) — apontamento fiscal; `valor` **não** entra no corpo, é derivado de litros × R$/l | qualquer autenticado — o Motorista só alcança o que é dele, e `motoristaId` é ignorado para ele |
| GET/POST/PUT | `/despesa?veiculoId=&motoristaId=&tipoDespesaId=&de=&ate=` (+ `/{id}`) — custo avulso; DELETE Admin+Supervisor | Admin, Supervisor, Operador |
| GET | `/tipodespesa?apenasAtivos=` (+ `/{id}`) — catálogo; POST/PUT/DELETE Admin+Supervisor | Admin, Supervisor, Operador |
| GET | `/categoriaveiculo?apenasAtivos=` (+ `/{id}`) — catálogo (RN33); POST/PUT/DELETE Admin+Supervisor | Admin, Supervisor, Operador |
| GET | `/tipocombustivel?apenasAtivos=` (+ `/{id}`) — catálogo; POST/PUT/DELETE Admin+Supervisor | **qualquer autenticado** (inclui Motorista): ele precisa do catálogo para lançar |
| GET | `/posto?apenasAtivos=` (+ `/{id}`) — rede credenciada; POST/PUT/DELETE Admin+Supervisor | **qualquer autenticado** (inclui Motorista) |
| GET | `/motorista` (+ `/{id}`) — **somente leitura**: os usuários com a role Motorista | Admin, Supervisor, Operador |
| GET | `/rota`, `/tipomanutencao?apenasAtivos=` (+ `/{id}`) | Admin, Supervisor, Operador |
| GET | `/rota/minhas` | **Motorista** (rotas do próprio, pelo `sub` do token) |
| GET | `/manutencao/lote/previa?tipoManutencaoId=` — última execução e pendentes por veículo ativo | Admin, Supervisor |
| POST | `/manutencao/lote`, `/manutencao/lote/realizadas` — tudo ou nada | Admin, Supervisor |
| POST/PUT | `/veiculo`, `/tipomanutencao`, `/manutencao`, `/manutencao/{id}/concluir`, `/manutencao/{id}/conclusao` | Admin, Supervisor |
| PUT | `/rota/{id}` | Admin, Supervisor, Operador |
| POST | `/rota`, `/rota/{id}/encerrar` | qualquer autenticado — o Motorista só alcança as próprias rotas |
| POST | `/rota/calcular` — distância/duração/polyline pela Google Routes API; **não persiste**, e a chamada é cobrada | qualquer autenticado |
| DELETE | `/{qualquer}/{id}` (não há DELETE de motorista) — `/veiculo/{id}` responde 422 se houver rota, abastecimento, despesa, manutenção ou documento (RN08) | **Admin, Supervisor** — exceto `/convite/{id}`, que é Admin |
| GET | `/health`, `/health/detail`, `/scalar/v1` | aberto |

## Infra e config

Serilog (console + arquivo diário, 7 dias), rate limit em `LimiteDeRequisicoes.cs`, sempre particionado por IP (global 200/min, política `auth` 10/min, `refresh` 30/min, `importacao` 10/min) — `AddFixedWindowLimiter` cria um contador único para o sistema inteiro, não use —, CORS por `Cors:AllowedOrigins`, health check do DbContext, Scalar em `/scalar/v1` com Bearer declarado. `AddInfrastructure` **derruba a inicialização** se `Jwt:Key` faltar ou tiver menos de 32 caracteres. Sem `Resend:ApiKey`, o e-mail cai no `LogEmailService` (imprime no console) — prático em dev.

### Observabilidade (OpenTelemetry)

`Observabilidade.cs` (`src/Api`) concentra métricas, traces e logs exportados por OTLP
([ADR-011](../wiki/ADR-011-Observabilidade-com-OpenTelemetry.md)). Quatro coisas a saber:

- **Tudo sai das variáveis padrão** `OTEL_EXPORTER_OTLP_ENDPOINT`/`_HEADERS`/`_PROTOCOL` e
  `OTEL_SERVICE_NAME`, lidas pelo SDK **e** pelo sink do Serilog (o sink recebe
  `chave => configuracao[chave]`, então `appsettings.json` e variável de ambiente valem para os
  dois). Protocolo (`http/protobuf`) e nome (`frota360-api`) estão no `appsettings.json`
  versionado; o endpoint e o token vêm do ambiente. **Sem endpoint, `AddObservabilidade` e
  `ExportarLogs` não registram nada** — testes e dev sem Grafana seguem iguais. Em Production a
  falta só gera um aviso no boot (não entrou em `ValidarConfiguracaoDeProducao`: monitoramento
  fora do ar não justifica derrubar a API).
- **Instrumentação**: ASP.NET Core, HttpClient (Google Routes, Resend), Npgsql (`AddNpgsql` nos
  traces, `AddNpgsqlInstrumentation` nas métricas) e runtime. Os logs saem pelo
  `Serilog.Sinks.OpenTelemetry`, não pelo provider de logging do OpenTelemetry: o Serilog substitui
  os providers do `Microsoft.Extensions.Logging`, e o repasse (`writeToProviders`) perderia as
  propriedades estruturadas. O Serilog já carrega `TraceId`/`SpanId` da `Activity` atual, então
  log e trace ficam ligados.
- **`/health` fora de tudo**: `DeveRastrear` o tira dos traces, `.DisableHttpMetrics()` das
  métricas HTTP e `NivelDoLogDeRequisicao` rebaixa a `Verbose` o log de requisição quando ele
  responde 200 (falha continua `Error`). O healthcheck do Docker (30 s) e o monitor externo
  (1 min) afogariam o resto.
- **O monitoramento já achou um bug.** No teste de alerta (Postgres parado), a API respondia
  **422** com *"An exception has been raised that is likely due to a transient failure"*: o
  `NpgsqlExecutionStrategy` embrulha a falha de conexão numa `InvalidOperationException`, e o
  `ExceptionMiddleware` a tratava como regra de negócio. O usuário via o texto do EF, e o alerta
  de 5xx não disparava — só o de latência, pelos timeouts. Agora `DbException` ou
  `InvalidOperationException` com `DbException`/`TimeoutException` na causa → **503**
  (`ExceptionMiddlewareTests`).
- **E-mail mascarado em todo log.** `MascaraDeEmail` (enricher do Serilog, `src/Api`) troca
  qualquer e-mail encontrado no **valor** de uma propriedade por `p***@dominio`, antes do console
  e do OTLP — a mensagem renderizada sai mascarada também. É pelo valor, e não pelo nome
  (`{Email}`, `{Para}`), para cobrir log novo sem ninguém lembrar. Não alcança texto de exceção.
  E o `ExportarLogs` exclui do OTLP o `LogEmailService`, que imprime o link com o token de
  convite/reset: no console de dev ele continua útil, e em produção só roda com o Resend mal
  configurado — o token não pode sair da instância.
- **Dev**: `docker compose --profile observabilidade up -d` sobe o `grafana/otel-lgtm` (Grafana
  em `localhost:3000`, OTLP em `4318`) e `--launch-profile observabilidade` aponta a API para ele.

O teste `ObservabilidadeTests` (suíte `Frota360.Api.Tests`) sobe um receptor OTLP falso em
Kestrel e confere que traces e logs chegam com o `Authorization` decodificado, o
`service.name`, o ambiente e as propriedades do log. ⚠️ O projeto de teste herda o
`appsettings.json` da API, e o `AllowedHosts` dele recusaria `127.0.0.1` com 400 — o receptor
sobrescreve para `*`.

### Banco: PostgreSQL (migração de 30/08/2026)

O banco era SQL Server e passou a ser **PostgreSQL 17** (provider `Npgsql.EntityFrameworkCore.PostgreSQL`), por custo e portabilidade: o Express tem teto de 10 GB, exige 2 GB de RAM e não roda em arm64, o que impedia uma instância Graviton menor na AWS. Não havia banco em produção, então as 12 migrations do SQL Server foram **apagadas e regeradas** como uma `Initial` única — o histórico antigo vive só no git. `docker compose up -d` na raiz sobe o banco de desenvolvimento.

Três acoplamentos precisaram de decisão, e os três valem para quem for mexer aqui:

**1. Fuso — hora local de Brasília, gravada sem fuso.** O Npgsql é estrito nos dois sentidos: `timestamptz` recusa `DateTimeKind.Unspecified` e `timestamp without time zone` recusa `Utc`, lançando exceção em vez de converter. O sistema grava **dois Kinds diferentes na mesma coluna** — `DateTime.Now` (`Local`) em `DataInclusao`/`DataHora`/`ExpiraEm`, e o `"aaaa-MM-dd"` que o front manda (desserializado como `Unspecified`) em `DataAbastecimento`/`DataInicio`/`DataPrevista`. `EncerrarRotaHandler` mistura os dois na mesma propriedade (`request.DataFim ?? DateTime.Now`), então nenhuma escolha de tipo de coluna resolve sozinha.

A solução é o `DataSemFusoConverter` (`src/Infrastructure/Data/`), aplicado a **todo** `DateTime`/`DateTime?` via `ConfigureConventions` no `Frota360DbContext`: ele descarta o Kind na escrita e mapeia tudo para `timestamp without time zone`. A leitura devolve `Unspecified`, então a API serializa as datas **sem sufixo `Z`** e o front as exibe verbatim — é por isso que as telas mostram o horário certo sem nenhuma conversão no cliente.

> **O fuso do processo faz parte da semântica dos dados.** Como tudo é `DateTime.Now`, o mesmo código grava BRT numa máquina brasileira e **UTC num container sem `TZ`** — sem erro nenhum, só 3 h de diferença. Por isso o `Dockerfile` fixa `ENV TZ=America/Sao_Paulo` (a imagem `aspnet:10.0` já traz o `tzdata`) e o `Program.cs` **registra o fuso efetivo na segunda linha do log**. Se aparecer `UTC` ali, o deploy está errado.

**A única data em UTC** é o `expires` do JWT (`TokenService`), porque o claim `exp` é epoch UTC por definição do protocolo — é um instante que sai do sistema num formato UTC-nativo. Os demais campos de expiração (`RefreshTokenExpiraEm`, `ResetSenhaExpiraEm`, `Convite.ExpiraEm`) usam `Now`: são gravados e comparados com o mesmo relógio, e mudá-los reintroduziria semântica misturada no banco.

Os defaults SQL das nove colunas de data usam `CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'`, e não `'UTC'`, pelo mesmo motivo — o container do Postgres roda em UTC, então `LOCALTIMESTAMP` ali **não** seria hora de Brasília. Na prática o default nunca dispara (todo insert seta a data no C#); manter a expressão coerente evita que ele se torne uma segunda semântica de fuso escondida.

**2. Collation — e-mail é normalizado no código.** A collation padrão do SQL Server era case-insensitive e fazia `Email == email` casar `Fulano@X.com` com `fulano@x.com` por acidente, sem nada no código pedir isso. O PostgreSQL compara texto de forma case-sensitive, então a garantia sumiria em silêncio: quem digitasse outra caixa não logaria, e dois cadastros "iguais" passariam pelo índice único. `EmailNormalizado.De` (`src/Domain/Common/`) reduz o e-mail à forma canônica, aplicado na escrita (`ConviteService.CriarParaEmpresaAsync`, único ponto de entrada — o `Usuario` nasce copiando `convite.Email`) e na leitura (`UsuarioRepository.GetByEmailAsync`/`ExisteEmailAsync`, `ConviteRepository.GetPendentesByEmailAsync`). A normalização mora no código, e não em `citext` ou numa collation da coluna, para a regra ficar explícita e independente de fornecedor. **Todo lookup novo por e-mail passa por ela.** Os hashes de token são Base64 e seguem case-sensitive de verdade — comparação exata é o correto para eles.

**3. Defaults e índices.** Os nove `HasDefaultValueSql("GETDATE()")` viraram `CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo'` (ver o item 1). Os índices filtrados passaram de `[CPF] IS NOT NULL` para `"CPF" IS NOT NULL` (aspas duplas).

**Dívida de fuso que sobra.** A política de hora local fechou os dois bugs de exibição de 3 h que existiam em `ConvitesPage.tsx` e `AuditoriaPage.tsx`. Continuam abertos:

- Alguns validators (`CreateVeiculoValidator`, `UpdateVeiculoValidator`, `AceitarConviteValidator`, `AtualizarPerfilValidator`) avaliam `DateTime.Now`/`Today` na **construção** e não numa lambda, congelando o "agora" pelo tempo de vida da instância no DI.
- `UpdateManutencaoValidator` não valida `DataPrevista`, embora o `Create` valide.
- Hora local **não serve multi-região**. Se um dia houver cliente fora do Brasil, o caminho é separar instantes reais (→ `timestamptz` em UTC) de datas de calendário (→ `DateOnly`/`date`), o que atinge entidades, DTOs, validators e `types.ts`. Hoje o recorte é uma transportadora brasileira, e o Brasil não tem horário de verão desde 2019 — não há transição a tratar.

### Deploy: EC2 única com Docker Compose

Três serviços em `docker-compose.prod.yml`: `db` (postgres:17), `api` e `caddy`. O Caddy faz
proxy reverso e termina o TLS com certificado automático do Let's Encrypt, substituindo um ALB.
**Só as portas 80 e 443 são publicadas no host** — nem o banco nem a API expõem porta, e a rede
`interna` tem sub-rede fixa (`172.28.0.0/16`).

O roteiro de subida e as variáveis obrigatórias estão em [deploy.md](deploy.md); o modelo de
configuração, em `.env.example` na raiz.

**CD: cada push na `main` vai para produção** (16/11/2026, [ADR-012](../wiki/ADR-012-Pipeline-de-CD.md)).
O job `deploy` do `ci.yml` só roda depois de `api`, `web` e `docker` e chama o
`.github/workflows/deploy.yml`, que publica `ghcr.io/paulovomscheidt/frota360-api:<sha>`, assume a
role `frota360-deploy` por OIDC e manda um **SSM Run Command** para a EC2 — não há porta 22 nem
chave da AWS guardada. Na instância, `scripts/deploy-ec2.sh` faz `pull` + `up --wait` e, se a
versão nova não ficar saudável, **volta a API para o SHA anterior** (gravado em
`.versao-implantada`). Por isso o `docker-compose.prod.yml` usa `image:` com `${API_TAG:?}` em vez
de `build:`: sem a tag ele falha, em vez de subir uma versão desconhecida. O ensaio local devolve
o `build:` pelo `docker-compose.local.yml`. Rollback é o mesmo workflow disparado à mão com o SHA
anterior — e **não desfaz migration**, então mudança destrutiva de schema só se corrige para a
frente.

**Como um segredo chega ao código.** Não há `IOptions<T>` no projeto: o valor sai do
`IConfiguration` — user-secrets em desenvolvimento, variável de ambiente `Secao__Chave` em
produção — e é lido de duas formas, conforme o caso. A integração com o Resend lê
`configuration["Resend:ApiKey"]` direto no serviço; quando o valor é usado em mais de um lugar
ou merece nome, vira um `sealed record` registrado como singleton no `Program.cs` — é o padrão
de `FrontendSettings` e de `GoogleRoutesSettings` (`GoogleRoutes:ApiKey`, chave de servidor da
Routes API, em `src/Domain/Common` porque quem a consumirá é a Infrastructure, que não enxerga
a Application). A chave do front é outra e não se confunde com esta — ver
`VITE_GOOGLE_MAPS_KEY` em [contexto-web.md](contexto-web.md).

**`GoogleRoutes:ApiKey` fica FORA de `ValidarConfiguracaoDeProducao` — decisão revisada e
mantida (08/09/2026).** Quando o `GoogleRoutesClient` ainda não existia, a ausência da chave era
uma pendência a reavaliar. Com o cliente no ar, a pergunta foi reaberta e **respondida em
definitivo: ela não entra**. A regra geral da seção acima — "configuração obrigatória em produção
derruba o boot" — não se aplica porque o cálculo de trajeto **não é obrigatório para a aplicação
funcionar**: é um recurso em desenvolvimento, e todo o resto do sistema (rota, abastecimento,
manutenção, custo, auditoria) opera sem ele.

O comportamento correto na falta da chave é o que já está implementado: `GoogleRoutesClient`
devolve `ResultadoCalculoRota.Falha`, o handler converte em `InvalidOperationException` e o
usuário recebe **422 naquela requisição** — o recurso indisponível, o sistema de pé. Derrubar o
boot faria uma feature inacabada bloquear o deploy de tudo o mais, que é exatamente o contrário
do que a validação de produção existe para proteger. **Não reabra sem que o cálculo de trajeto
tenha virado caminho obrigatório de alguma tela.**

**Quatro decisões que não são óbvias e têm motivo:**

**1. A sub-rede é fixa porque o `ForwardedHeaders` depende dela.** Atrás do proxy, toda
requisição chega com o IP do Caddy. Sem tratar os `X-Forwarded-*`, `LogAuditoria.IpOrigem`
gravaria sempre o mesmo IP, o rate limiter transformaria o teto da política `auth` num
limite **compartilhado por todos os usuários**, e o `Location` das respostas 201 devolveria a
URL interna do Docker. O `Program.cs` limpa `KnownNetworks`/`KnownProxies` — cujos padrões são
só loopback, e por isso ignorariam o Caddy em silêncio — e declara a sub-rede vinda de
`ProxyReverso__RedeConfiavel`. **Mudou a sub-rede no compose? Mude a variável junto.**
A trava contra forja é dupla: o middleware só aceita os headers de `KnownNetworks`, e a porta
8080 nunca é publicada, então o proxy é o único caminho até a API.

**2. Log só no console, com rotação no compose.** O sink de arquivo do Serilog fica desativado
em Production ([Program.cs](../apps/api/src/Api/Program.cs)) por dois motivos: em container o
arquivo se perde a cada deploy, e sem escrita em disco a API pode rodar como o usuário `app`,
sem privilégio. O log vai para o stdout, e **os três serviços declaram `max-size`/`max-file`** —
o driver `json-file` do Docker não tem limite por padrão, e log sem teto enche o disco da
instância, derrubando tudo.

**3. Migrations no boot** (`MigracaoDeBanco`), só em Production e Staging, com retry de até 10
tentativas e backoff. O `depends_on: service_healthy` cobre apenas a primeira subida; se o
Postgres reiniciar depois, é o retry que evita o loop de reinício. A limitação é real e está
documentada na própria classe: aplicação automática, sem revisão humana nem rollback.

**4. `caddy_data` precisa ser persistido.** É onde ficam os certificados. Sem o volume, cada
redeploy pede certificado novo e o Let's Encrypt corta em 5 emissões duplicadas por semana.

**5. O backup do Postgres roda fora do compose.** Um timer do systemd faz `pg_dump` a cada 6 horas
e envia ao S3 (`scripts/backup-postgres.sh`, `infra/systemd/`), instalado pelo `deploy-ec2.sh`. A
role da instância só tem `s3:PutObject`, então restaurar exige uma URL pré-assinada. O alerta é por
**ausência** de sucesso (`frota360_backup_ultimo_sucesso`), o que cobre também timer parado. Ver
[deploy.md](deploy.md) (§ Backup do Postgres) e o [ADR-014](../wiki/ADR-014-Backup-do-PostgreSQL-no-S3.md).

### Dívida técnica

Pendências conhecidas:

- **Monitor de disponibilidade.** O check externo de `/health` (Synthetic Monitoring) é configurado
  no Grafana Cloud, fora do repositório — ver [deploy.md](deploy.md) (§ Monitoramento).
- **Segredos em arquivo.** O `.env` na instância é o caminho da primeira fase; a migração para o
  AWS SSM Parameter Store não muda o compose — basta um script de boot que gere o mesmo arquivo.
- **Rate limiter em memória.** Zera a cada redeploy e não é compartilhado entre réplicas. Não é
  problema com uma instância só.
- Validators que congelam o "agora" na construção, e `UpdateManutencaoValidator` sem validação
  de `DataPrevista` (ver a dívida de fuso acima).

## Testes

Três suítes, com papéis distintos.

### `tests/Frota360.Tests` — unitários, sem banco

xUnit + NSubstitute. Referencia apenas Application e Domain, então cobre handlers, mappings, validators e services com repositório mockado. É a suíte rápida: roda em ~1 s e não precisa de Docker.

O recorte que isso impõe: `VeiculoValidatorTests` cobre o **formato** da placa (RN09) e `VeiculoHandlersTests` cobre a **normalização** e a recusa da RN08, mas as garantias que moram no banco não aparecem aqui — a checagem em `UsuarioService`/`DeleteVeiculoHandler` é o que se testa, e ela existe justamente para transformar a violação em 422 com mensagem antes de o banco estourar.

### `tests/Frota360.Api.Tests` — a camada HTTP, sem subir a aplicação

Nasceu em 13/11/2026, quando o quality gate do SonarCloud mostrou que nenhuma suíte alcançava
`src/Api`. Testa controllers e middlewares isolados: o controller é instanciado com serviço e
validator substituídos (e um `IConfiguration` em memória), e o `ExceptionMiddleware` roda sobre um
`DefaultHttpContext` com o corpo num `MemoryStream`. Não usa `WebApplicationFactory` — a montagem
do `Program.cs` exigiria Jwt, banco e as demais configurações de boot.

| Arquivo | O que garante |
|---|---|
| `ExceptionMiddlewareTests` | cada exceção vira o status e a mensagem do envelope (422 e 404 repassam o texto; 400, 401 e 500 usam mensagem fixa, sem vazar detalhe interno), e sem exceção a resposta do próximo passa intacta |
| `BackofficeControllerTests` | `X-Backoffice-Key` ausente, vazio ou errado dá 401 sem provisionar; sem `Backoffice:ApiKey` configurada é 401 até com header vazio; request inválido dá 400 com os erros; chave certa provisiona e devolve 201 |
| `Controllers/<X>ControllerTests` e `ConsultaControllersTests` (os outros 15 controllers; o segundo junta os três só de leitura — custo, auditoria e motorista) | o contrato HTTP de cada action: validator recusando dá 400 com os erros **sem despachar nada**, `null`/`false` do handler vira 404 com a mensagem, create devolve 201 apontando para `GetById`, e o que o controller repassa ao dispatcher (id, filtro, corpo) chega intacto. `AuthControllerTests` e `ConviteControllerTests` provam também os cookies: login, refresh e aceite emitem os dois, logout os expira, e falha não emite nenhum |
| `Services/CurrentUserServiceTests` | as claims do ASP.NET e as curtas do JWT (`sub`, `name`, `email`) são lidas; token sem `empresaId` ou com id não numérico vira 401; nome e e-mail ausentes não derrubam a requisição |
| `Services/SessaoCookiesTests` | os dois cookies saem `HttpOnly`, `Secure`, `SameSite=None`, `Path=/`, com 1 h e 7 dias; a limpeza usa os mesmos atributos, senão o navegador não os reconhece |
| `Services/LeitorDePlanilhaTests` | arquivos hostis de verdade são recusados com mensagem e sem derrubar o processo: XXE, expansão de entidades, bomba de compactação, XML aninhado, macro, arquivo que não é planilha; e o modelo gerado é lido de volta |
| `Services/ResumoSemanalWorkerTests` | só age na segunda a partir das 7h; erro do serviço não escapa; ligado por padrão só em Production |
| `Composicao/InjecaoDeDependenciaTests` | a DI de `AddApplication` + `AddInfrastructure` montada como no `Program.cs` (configuração em memória, `ValidateOnBuild`) resolve **todo** serviço `Frota360.*`; sem connection string ou com `Jwt:Key` curta o boot cai dizendo o quê; em Production, o que falta é listado de uma vez; com chave do Resend o e-mail sai por ele, sem ela só é logado; `OnMessageReceived` lê o token do cookie sem sobrepor o header; `OnChallenge`/`OnForbidden` respondem 401/403 no envelope |
| `Composicao/TokenServiceTests` | o token emitido passa na validação do **mesmo** JwtBearer que o `AddInfrastructure` configura, com as claims da sessão e validade de 1 h em UTC; assinado com outra chave é recusado; o refresh token tem 64 bytes aleatórios |

O `TokenService` é da Infrastructure, mas o teste mora aqui de propósito: o que importa provar é a
volta completa (emitir → validar), e só esta suíte enxerga as duas pontas. A `Composicao` replica
os registros que o `Program.cs` faz fora das duas extensões (`ICurrentUserService`,
`FrontendSettings`, `GoogleRoutesSettings`) — registrou outro lá, replique em `Composicao.Servicos`.

O `Program.cs` fica **fora da cobertura**, no SonarCloud e no relatório consolidado: é a raiz de
composição, e a última linha (`await app.RunAsync()`) não é alcançável por teste. É a única
exclusão além das migrations — e o que nele é testável, a DI, é coberto pela `Composicao`.

### `tests/Frota360.IntegrationTests` — contra PostgreSQL de verdade

O único projeto que referencia Infrastructure. Sobe um `postgres:17` descartável por execução via **Testcontainers**, aplica as migrations com `MigrateAsync` (e não `EnsureCreated`, que pularia justamente o artefato sob teste) e roda os repositórios reais. Não usa o container de desenvolvimento nem os appsettings, então rodar os testes nunca mexe nos dados de quem está desenvolvendo.

Existe porque `dotnet test` da suíte unitária **não prova nada** sobre provider, mapeamento de tipo, `DateTimeKind`, collation, índice filtrado ou tradução de query — tudo o que a migração para PostgreSQL mexeu. Cobre:

| Arquivo | O que garante |
|---|---|
| `PoliticaDeDataTests` | os três Kinds (`Local` do `DateTime.Now`, `Unspecified` do front, `Utc` como regressão) gravam na mesma coluna; o relógio de parede sobrevive ao round-trip e volta `Unspecified`; a coluna é mesmo `timestamp without time zone` |
| `SchemaERestricoesTests` | as migrations criam as 9 tabelas; lookup de e-mail ignora caixa; índice filtrado `(EmpresaId, CPF)` aceita vários nulos, barra duplicata e permite o mesmo CPF em empresas diferentes; `Usuario.Email` é único **global**; `numeric(10,2)` preserva centavo |
| `DespesaRepositoryTests` | CRUD com as três navegações carregadas; despesa de outra empresa "não existe"; os filtros por veículo, motorista, tipo e período (com o "até" inclusivo às 23h30); paginação sem repetir linha quando todas têm a mesma data; o resumo soma **o mesmo recorte** da consulta e volta zerado sem lançamentos; `ExisteCom*` só enxerga a própria empresa |
| `EnvioResumoSemanalRepositoryTests` | destinatários são Admin e Supervisor ativos que não desligaram; a reserva vale uma vez por usuário e semana, inclusive com cinco tentativas simultâneas |
| `TraducaoDeConsultaTests` | filtro `de`/`ate` inclui o próprio dia final; `Status` persiste como texto e volta como enum; o `OrderBy` com condicional traz pendentes primeiro apesar do texto; `GetAllAsync` recorta pela empresa. **Custos:** as duas origens viram uma lista só, a paginação não repete linha entre elas, o recorte por motorista descarta manutenção, o `GroupBy` com navegação na chave traz nome e placa, e as cinco consultas do read model recortam pela empresa |

Dois detalhes de infraestrutura, ambos comentados no código: o **resource reaper do Testcontainers fica desligado** (no Docker Desktop em Windows ele falha ao baixar e derruba a suíte antes do primeiro teste — a fixture descarta o container por conta própria), e o gerador de valores únicos é **compartilhado entre as classes**, porque elas dividem o mesmo banco e contadores separados colidem no índice único de e-mail.

Exige Docker no ar, que já é pré-requisito do projeto — inclusive **no CI**, e é por isso que o
job `api` do workflow roda em `ubuntu-latest` (runner Linux, com daemon Docker) e **não** declara
um bloco `services: postgres:`. O container é gerenciado pela própria `BancoFixture`; um service
do GitHub Actions ficaria de pé sem ninguém usar. As duas suítes são passos separados no job
para o log dizer de imediato se quebrou lógica ou banco.

### Cobertura e SonarCloud

As três suítes coletam cobertura pelo `coverlet.collector` com o `coverlet.runsettings` da raiz do
app, que gera **OpenCover** (o formato que o SonarCloud lê para C#) e Cobertura, e tira
`**/Migrations/*.cs` da conta — código gerado pelo EF não é código autoral. O número oficial do
backend sai de um comando só, da raiz do monorepo:

```powershell
./scripts/cobertura-api.ps1 -Abrir
```

Ele builda em Release, roda as três suítes (exige Docker, pela de integração), junta os três
`TestResults/<guid>/coverage.opencover.xml` com o **ReportGenerator** — ferramenta local, fixada
em `apps/api/dotnet-tools.json` e restaurada pelo próprio script — e abre
`TestResults/relatorio/index.html`. O `Program.cs` sai da conta no filtro do ReportGenerator, a
mesma exclusão do `sonar.coverage.exclusions`. Termina com código 1 abaixo de `-Minimo` (75).

No CI, o job `api` roda as três suítes em passos separados e depois o **mesmo script** com
`-SomenteRelatorio`, que só consolida o que já está em `TestResults`: o número do CI e o local são
o mesmo cálculo. O resumo em Markdown vai para o job summary, o HTML sai como artefato
`relatorio-cobertura-api` e o job reprova abaixo de 75%. Os OpenCover continuam saindo como
`cobertura-api`, que o job `sonar` entrega ao scanner — é como a Infrastructure, coberta só pela
suíte de integração, entra no número de lá.

⚠️ **Até 13/11/2026 o runsettings excluía `CompilerGeneratedAttribute`**, e isso tirava da conta o
corpo de todo método `async` e de toda lambda — o compilador os move para classes geradas. O
relatório media só o código síncrono: 2.034 linhas cobríveis em vez de 4.437, e o
`ExceptionMiddleware` aparecia com 100% porque só o construtor era contado. No lugar entrou
`SkipAutoProps`, que tira só os `{ get; set; }` triviais. A medição honesta derrubou o ponto de
partida de 68,4% para **58,8%**; os testes da camada Api, da composição, dos validators e do
`DespesaRepository` o levaram a **82,0%** (3.639 de 4.437 linhas).

O job `sonar` usa o **SonarScanner for .NET** (`begin` → `dotnet build` → `end`) a partir da raiz
do monorepo. O C# é analisado pelo build; o TypeScript do front, o YAML e o Dockerfile entram
pelo `sonar.scanner.scanAll`, que é o padrão do scanner. Ficam fora da análise as migrations, o
`schema.d.ts` gerado e os testes do front.

⚠️ O número do SonarCloud **não é o mesmo** do relatório consolidado, por dois motivos. O badge
soma o front ao backend — o número do backend está em Measures → Coverage → `apps/api`. E, mesmo
nessa pasta, o Sonar fica uns 2 pontos abaixo: para arquivo que **não aparece** no OpenCover ele
calcula as linhas executáveis por conta própria e as dá como descobertas. São os DTOs e entidades
cujo único código é inicializador de propriedade (`= string.Empty`, `= new List<>()`): o coverlet
não instrumenta o construtor implícito que os executa, e o Sonar conta ~121 linhas que o
relatório local não enxerga. Não há o que testar ali — é diferença de método, e a meta de 75% é
cumprida nos dois com folga.

### O que continua manual

O que os testes de integração não alcançam é a jornada pela interface. Vale repetir à mão depois de mexer em `Frota360DbContext`, migration ou provider:

| Passo | O que prova |
|---|---|
| `POST /backoffice/empresa` → abrir o `linkConvite` → criar o Admin (ou `./scripts/seed-dev.ps1`) | o bootstrap inteiro: sequence, seed dos 10 `TiposManutencaoPadrao`, envio do convite |
| Lançar abastecimento com a data de hoje e conferir a data **exibida** | erro de um dia aqui significa que o mapeamento saiu como `timestamptz` |
| Abrir `/auditoria` como Admin | `LogAuditoria.Id` como `bigint`, os 3 índices compostos e a paginação na tela |
| `GET /health` | health check do `DbContext` contra o banco real |

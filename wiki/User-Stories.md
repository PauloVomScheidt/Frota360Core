# User Stories

Histórias de usuário por papel, com critérios de aceite e os requisitos ([RF/RN](Requisitos)) que cada uma cobre. As personas vêm do RFC:

| Persona | Papel |
| :---- | :---- |
| **Ana Paula**, analista administrativa | Admin |
| **Carlos**, gestor de frota | Supervisor |
| **Operador de pátio** | Operador |
| **Roberto**, motorista há 12 anos, usa o celular | Motorista |

---

## Equipe Frota360 (backoffice)

### US01 — Provisionar uma empresa cliente
**Como** equipe Frota360, **quero** cadastrar uma empresa nova **para que** o primeiro administrador dela receba o acesso.

* A chamada exige o cabeçalho `X-Backoffice-Key`; sem ele, ou com a chave errada, responde 401.
* A empresa nasce com os catálogos padrão de tipos de manutenção, despesa e combustível.
* O primeiro Admin recebe um convite por e-mail.

*Cobre:* RF06.

---

## Convidado

### US02 — Aceitar um convite
**Como** pessoa convidada, **quero** criar minha conta pelo link do e-mail **para** começar a usar o sistema.

* Antes de criar a conta, a tela mostra a empresa, o e-mail e o papel do convite.
* Convite expirado (7 dias), já usado ou substituído por outro mostra "inválido, já utilizado ou expirou".
* A senha exige 6 caracteres, uma maiúscula e um número; CPF e nascimento são opcionais.
* Ao aceitar, já entro no sistema, sem precisar fazer login.

*Cobre:* RF04, RF08, RN03, RN20.

---

## Todos os papéis

### US03 — Entrar e continuar conectado
**Como** usuário, **quero** entrar com e-mail e senha e não ser desconectado a cada hora **para** trabalhar sem interrupção.

* E-mail com maiúsculas ou minúsculas funciona igual.
* A sessão se renova sozinha por até 7 dias; depois disso, volto ao login.
* "Sair" encerra a sessão também no servidor.

*Cobre:* RF01, RF02, RN04.

### US04 — Recuperar a senha
**Como** usuário, **quero** redefinir minha senha pelo e-mail **para** voltar a entrar quando a esquecer.

* A mensagem é a mesma exista ou não o e-mail, para não revelar quem tem conta.
* O link vale 30 minutos e, depois de usado, encerra as sessões abertas.

*Cobre:* RF03.

### US05 — Corrigir meu cadastro
**Como** usuário, **quero** ver e corrigir meu nome, CPF e data de nascimento **para** manter meus dados corretos.

* Só altero os meus dados; não existe edição do cadastro de outra pessoa.
* CPF já usado por outra pessoa da empresa é recusado com mensagem.

*Cobre:* RF10, RN03.

---

## Admin (Ana Paula)

### US06 — Convidar a equipe
**Como** Admin, **quero** convidar pessoas por e-mail já com o papel definido **para** dar acesso só ao que cada uma precisa.

* Escolho entre Admin, Supervisor, Operador e Motorista.
* Posso cancelar um convite pendente.
* Reenviar convite para o mesmo e-mail invalida o anterior.

*Cobre:* RF07, RN20.

### US07 — Administrar usuários
**Como** Admin, **quero** mudar o papel de alguém ou desativar a conta **para** acompanhar mudanças na equipe.

* A mudança de papel ou a desativação encerra a sessão da pessoa na hora.
* O sistema não deixa a empresa ficar sem nenhum Admin ativo.
* Ninguém é excluído: a conta desativada preserva o histórico de rotas e gastos.

*Cobre:* RF09, RN08, RN15.

### US08 — Saber quem alterou o quê
**Como** Admin, **quero** consultar a trilha de alterações **para** responder "quem mudou isto e quando".

* Filtro por tipo de registro, ação, pessoa e período.
* Cada linha mostra autor, papel, data, a frase do que aconteceu e, nas edições, o "de → para" de cada campo.
* Ninguém, nem o Admin, edita ou apaga uma linha da trilha.

*Cobre:* RF31, RF32, RN18.

---

## Supervisor (Carlos)

### US09 — Cadastrar a frota
**Como** Supervisor, **quero** cadastrar veículos com nome, marca, placa e odômetro **para** ter a frota no sistema.

* Placa aceita nos formatos Mercosul e antigo, em qualquer caixa, e gravada em maiúsculas.
* Placa já cadastrada na empresa é recusada com mensagem.
* Veículo com histórico (rota, abastecimento, despesa ou manutenção) não pode ser excluído, mas pode ser inativado.
* Veículo inativo sai das listas e dos lançamentos novos, e continua no histórico e nos relatórios.
* A lista mostra se cada veículo está em rota ou disponível.

*Cobre:* RF11, RF12, RF13, RN02, RN05, RN08, RN09, RN23.

### US10 — Planejar a manutenção preventiva
**Como** Supervisor, **quero** agendar manutenções por quilometragem e data **para** não deixar revisão vencer.

* Escolho o tipo num catálogo da empresa; tipo inativo não aparece para lançamento novo.
* O sistema sugere a quilometragem: a partir da última execução ou, se nunca foi feita, no próximo múltiplo do intervalo (um veículo com 9.999 km recebe a revisão de 10.000 aos 10.000 km).
* O tipo define o que preciso informar: bateria, que vence por tempo, é agendada só com o prazo, sem quilometragem.
* Não consigo agendar duas manutenções pendentes iguais (mesmo veículo, tipo e km).
* A manutenção aparece como **atrasada** quando o odômetro ou a data passam do previsto, e como **vencendo** quando faltam até 500 km ou 15 dias.
* Ao concluir, informo km, data e custo, e o odômetro do veículo avança se for o caso.
* Ao concluir, o sistema propõe a próxima manutenção pelo intervalo do tipo, em km e em meses. Posso ajustar ou recusar.
* Se concluí com um dado errado ou sem o custo, corrijo a conclusão, e a auditoria guarda o que mudou.
* Lanço a mesma manutenção em vários veículos de uma vez, como a troca de pneus da frota: a fazer, com o km de cada um, ou já feita, mesmo em data passada, com o total da nota dividido entre eles.

*Cobre:* RF20, RF21, RF22, RF23, RF39, RN12, RN14, RN17, RN24, RN28.

### US11 — Ver o custo da frota
**Como** Supervisor, **quero** ver combustível, manutenção e despesas juntos **para** saber quanto custa cada veículo por quilômetro.

* Filtro por veículo, motorista, origem do custo e período.
* Cada veículo mostra total, km rodado, R$/km e km/l.
* Os totais valem para o filtro inteiro, não só para a página exibida.
* Exporto para Excel o que está filtrado na tela.

*Cobre:* RF27, RF29, RF33, RF35.

### US12 — Manter os catálogos
**Como** Supervisor, **quero** manter tipos de manutenção, de despesa, de combustível e os postos credenciados **para** padronizar os lançamentos.

* Nome repetido no mesmo catálogo é recusado.
* Item em uso não é excluído: é inativado, e continua aparecendo no histórico.

*Cobre:* RF20, RF26, RF28, RN08, RN17.

### US20 — Trazer a frota de uma planilha
**Como** Supervisor, **quero** importar os veículos e as manutenções que já controlo no Excel **para** começar a usar o sistema sem digitar tudo de novo.

* Baixo um modelo com as colunas e as instruções.
* Vejo o que está errado, linha a linha, antes de qualquer gravação.
* Nada é gravado enquanto houver erro, e importar de novo não duplica.
* O Admin pode convidar os motoristas pela mesma planilha.

*Cobre:* RF41, RN23, RN30.

### US21 — Conferir quilometragem sem rota
**Como** Supervisor, **quero** ver quando um veículo andou sem rota registrada **para** descobrir rotas esquecidas e uso fora do combinado.

* Vejo quantos intervalos há para conferir e quantos km somam.
* Cada um traz o período, as rotas vizinhas e os abastecimentos do meio.
* Escrevo o que explica o intervalo, e ele sai da lista.

*Cobre:* RF42, RN31.

---

## Gestão (Admin, Supervisor, Operador)

### US13 — Começar o dia pelo dashboard
**Como** gestão, **quero** ver num só lugar o que precisa de atenção **para** agir antes do problema.

* Mostra quantos veículos estão em rota, o custo e o km do mês, o custo por km e o consumo médio.
* Lista as manutenções atrasadas ou vencendo e as rotas abertas há muito tempo, cada uma com atalho para a tela de detalhe.
* Mostra a evolução do custo nos últimos 6 meses.
* Mesmo sem abrir o sistema, Admin e Supervisor recebem às segundas um e-mail com as manutenções e os documentos vencidos ou perto de vencer. Quem não quiser desliga no perfil.

*Cobre:* RF30, RF36, RF38, RN14, RN25, RN27.

### US14 — Controlar as rotas
**Como** gestão, **quero** abrir, acompanhar, corrigir e encerrar rotas **para** saber quem está com qual veículo e quanto rodou.

* Abrir exige motorista e veículo da empresa e um odômetro inicial maior ou igual ao atual do veículo.
* Veículo ou motorista que já está em rota não abre outra antes de encerrar a atual.
* Os endereços têm autocomplete, e posso calcular distância, duração e trajeto no mapa.
* Na lista, posso ver todas as rotas, só as abertas ou só as encerradas.
* Encerrar exige odômetro final maior ou igual ao inicial e data de fim não anterior à de início.
* Ao encerrar, o km percorrido é calculado e a ficha do veículo é atualizada.

*Cobre:* RF15, RF16, RF17, RF18, RN06, RN07, RN10, RN12, RN19, RN22.

### US15 — Lançar despesas avulsas
**Como** gestão, **quero** lançar pedágio, multa, IPVA e seguro **para** que entrem no custo do veículo.

* Veículo e tipo são obrigatórios; o motorista é obrigatório só nos tipos marcados assim no catálogo (multa tem dono, IPVA não).
* O rodapé mostra quantidade e total do filtro inteiro.
* Para uma multa, informo veículo, data e hora, e o sistema mostra quem estava com ele e leva os dados para o lançamento.

*Cobre:* RF28, RF33, RF37, RN21, RN26.

### US19 — Acompanhar os documentos da frota
**Como** gestão, **quero** saber quando vencem o licenciamento, o seguro e a CNH **para** renovar antes de rodar irregular.

* Cada documento é de um veículo ou de um motorista, e o aviso começa 30 dias antes do vencimento.
* Renovei? Troco a data no mesmo documento. Quem cadastra e renova é Admin e Supervisor.
* CNH vencida gera aviso, mas não impede abrir rota.
* O motorista vê a validade da própria CNH no perfil.
* O menu mostra, ao lado de "Documentos", quantos estão vencidos ou vencendo.

*Cobre:* RF38, RN27.

---

### US22 — Saber se a manutenção está sendo feita no prazo
**Como** gestor, **quero** ver quantas manutenções foram feitas no prazo no mês **para** saber se a operação está melhorando.

* Vejo o percentual, a conta por trás dele, a meta e o mês anterior.
* Abro a lista das atrasadas e das feitas fora do prazo.
* O Admin define a meta.

*Cobre:* RF43, RN32.

---

### US23 — Comparar veículos parecidos
**Como** gestor, **quero** agrupar os veículos por categoria **para** comparar o custo de uma van com o de outras vans, e não com o de um caminhão.

* Já encontro seis categorias prontas; Admin e Supervisor criam, renomeiam e inativam.
* A categoria é opcional, e a lista de veículos avisa quantos estão sem.
* Filtro a frota e os custos por categoria.

*Cobre:* RF44, RN33.

---

### US24 — Ver em um lugar só onde a frota perde dinheiro
**Como** gestor, **quero** acompanhar poucos números do mês com meta **para** decidir onde agir primeiro.

* Vejo km sem rota, preço do combustível, uso da frota e custo por km ao lado da manutenção no prazo.
* Cada número mostra a meta e o mês anterior, e leva aos registros por trás dele.
* Sem dado suficiente, vejo "—" e o motivo, nunca zero.
* O Admin define as metas da empresa.

*Cobre:* RF45, RN34, RN35, RN36, RN37.

---

### US25 — Saber se posso confiar no número
**Como** gestor, **quero** ver o que falta em cada número **para** corrigir antes de decidir por ele.

* Ao lado dos custos e dos indicadores, vejo quantos pontos há para conferir.
* Cada ponto explica o efeito no número e, quando dá para corrigir, abre a tela certa já filtrada.
* Sem pendência conhecida, vejo "Nada a conferir".

*Cobre:* RF46, RN38.

---

### US26 — Mostrar o histórico do veículo a quem vai comprá-lo
**Como** gestor, **quero** um documento com a história do veículo **para** valorizar a revenda e prestar contas.

* Escolho a versão para terceiros ou a interna e salvo em PDF.
* A versão para terceiros traz odômetro, manutenções, atrasos e documentos, sem custos nem nomes.
* O documento diz de que período são os registros e que não é laudo.

*Cobre:* RF47, RN39.

---

### US27 — Saber em qual posto o combustível rende mais
**Como** gestor, **quero** comparar o rendimento dos postos **para** não escolher só pelo preço.

* Vejo, por combustível, se o posto rende mais, menos ou sem diferença relevante.
* A comparação é de cada veículo com ele mesmo, então caminhão pesado não prejudica o posto que o atende.
* Com poucos registros, a tela diz isso em vez de arriscar um número.

*Cobre:* RF48, RN40.

---

## Motorista (Roberto)

### US16 — Abrir e encerrar a minha rota
**Como** motorista, **quero** abrir a rota ao sair e encerrá-la ao chegar **para** registrar a viagem sem burocracia.

* Vejo só as minhas rotas; a rota de outro motorista não existe para mim.
* Ao abrir, informo veículo, odômetro e endereços; o motorista é sempre eu.
* A tela destaca a rota em andamento, com os botões de abastecer e encerrar.

*Cobre:* RF15, RF17, RF19, RN12, RN16.

### US17 — Lançar o abastecimento na estrada
**Como** motorista, **quero** registrar o abastecimento com a nota fiscal **para** prestar contas do combustível.

* Informo combustível, posto, litros, preço por litro, odômetro e nota fiscal; o total é calculado sozinho.
* Com rota aberta, só consigo lançar no veículo dessa rota, e o lançamento fica vinculado a ela.
* Vejo a estimativa de km/l enquanto preencho.
* Sou avisado, sem ser impedido de salvar, quando os litros ou o odômetro parecem errados.
* Vejo só os abastecimentos lançados para mim, inclusive os que a gestão lançou no meu nome.

*Cobre:* RF25, RF27, RF40, RN11, RN13, RN16, RN29.

### US18 — Conferir o veículo antes de sair
**Como** motorista, **quero** consultar os veículos e as manutenções **para** saber se o caminhão está em dia.

* Vejo odômetro, placa e situação dos veículos, sem poder alterá-los.
* Vejo as manutenções e se estão atrasadas, sem ver o custo.

*Cobre:* RF24, RN01.

# Referência da API

Base: `https://api.frota360app.com.br/api/v1` (desenvolvimento: `https://localhost:7271/api/v1`). A versão também é aceita pelo cabeçalho `api-version`.

A documentação interativa (Scalar, OpenAPI) fica em **`/scalar/v1`**, disponível só em desenvolvimento.

## Autenticação

O login devolve a identidade no corpo e a sessão em dois cookies `HttpOnly`; o navegador os anexa sozinho às chamadas seguintes. Para clientes fora do navegador (Scalar, `curl`), o cabeçalho `Authorization: Bearer <token>` também é aceito.

O `EmpresaId` nunca é enviado pelo cliente: vem do token.

## Envelope de resposta

Toda resposta, de sucesso ou de erro, usa o mesmo formato:

```json
{
  "sucesso": true,
  "mensagem": "Veículo cadastrado com sucesso.",
  "dados": { "id": 3, "placa": "ABC1D23", "emRota": false },
  "erros": []
}
```

## Erros

| Status | Quando | `mensagem` / `erros` |
| :---- | :---- | :---- |
| 400 | Dados inválidos (validação) | `"Dados inválidos."` + um erro por campo: `"Placa: formato inválido"` |
| 401 | Sem sessão ou sessão expirada | Mensagem fixa; o front tenta renovar a sessão uma vez |
| 403 | Papel sem permissão para a ação | Mensagem fixa |
| 404 | Registro inexistente — **ou de outra empresa, ou de outro motorista** | `"Veículo 99 não encontrado."` |
| 413 | Arquivo grande demais | `"O arquivo enviado é grande demais."` |
| 422 | Regra de negócio violada | Texto para o usuário final, exibido literalmente: `"Já existe um veículo com a placa ABC1D23 nesta empresa."` |
| 429 | Limite de requisições por IP excedido | `"Muitas requisições. Tente novamente em instantes."` |
| 500 | Erro inesperado | Mensagem genérica; o detalhe fica só no log |

## Paginação

Seis recursos paginam no servidor: `/rota` (inclusive `/rota/minhas`), `/manutencao`, `/abastecimento`, `/despesa`, `/custo` e `/auditoria`. Parâmetros `pagina` (a partir de 1) e `tamanhoPagina` (máximo 100). A resposta traz:

```json
{ "itens": [ ... ], "pagina": 1, "tamanhoPagina": 20, "total": 137, "totalPaginas": 7 }
```

Os totais de rodapé ("N lançamentos · R$ X") vêm de endpoints `/resumo` com os mesmos filtros, nunca da soma da página.

As demais listas (veículos, motoristas, usuários, convites, catálogos) vêm inteiras: são limitadas pelo tamanho da frota e da equipe.

## Endpoints

"Gestão" = Admin, Supervisor e Operador. "Todos" = qualquer usuário autenticado.

### Acesso e conta

| Método | Rota | Acesso |
| :---- | :---- | :---- |
| POST | `/auth/login`, `/auth/esqueci-senha`, `/auth/redefinir-senha` | Anônimo, 10 req/min por IP |
| POST | `/auth/refresh` | Anônimo, 30 req/min por IP |
| POST | `/auth/logout` | Todos |
| POST | `/auth/alterar-senha` | Todos (a própria senha; 10 req/min por IP) |
| POST | `/backoffice/empresa` | Cabeçalho `X-Backoffice-Key` |
| POST | `/convite/consultar`, `/convite/aceitar` | Anônimo |
| GET · POST · DELETE | `/convite`, `/convite/{id}` | Admin |
| GET | `/usuario` | Admin |
| PUT | `/usuario/{id}/role`, `/usuario/{id}/ativo` | Admin |
| GET · PUT | `/usuario/perfil` | Todos (o próprio cadastro) |

### Frota e operação

| Método | Rota | Acesso |
| :---- | :---- | :---- |
| GET | `/veiculo`, `/veiculo/{id}` | Todos (resposta traz `emRota` e `ativo`) |
| GET | `/veiculo/{id}/dossie?interno=` | Gestão — histórico do veículo; custo e observação só com `interno=true` |
| POST · PUT | `/veiculo` | Admin, Supervisor |
| GET | `/motorista`, `/motorista/{id}` | Gestão (somente leitura) |
| GET | `/rota?ativo=`, `/rota/{id}` | Gestão |
| GET | `/rota/minhas` | Motorista (as próprias) |
| GET | `/rota/resumo?de=&ate=` | Todos (o motorista recebe só o próprio km) |
| GET | `/rota/condutor?veiculoId=&momento=` | Gestão — quem estava com o veículo no momento: `Confirmado`, `Possivel` ou `SemRegistro` |
| GET | `/rota/intervalos` | Gestão — km que o veículo andou sem rota registrada, com as rotas vizinhas e a explicação |
| PUT | `/rota/{id}/intervalo` | Admin, Supervisor — explica o km sem rota anterior a esta rota |
| POST | `/rota`, `/rota/{id}/encerrar` | Todos (o motorista só as próprias) |
| POST | `/rota/calcular` | Todos — consulta cobrada à Google, não grava nada |
| PUT | `/rota/{id}` | Gestão |
| GET | `/documento`, `/documento/{id}`, `/documento/resumo` | Gestão — vencimentos, com a situação já calculada |
| POST · PUT | `/documento` | Admin, Supervisor (renovar é o `PUT` da nova data) |

### Manutenção

| Método | Rota | Acesso |
| :---- | :---- | :---- |
| GET | `/manutencao?veiculoId=&status=&de=&ate=&semCusto=`, `/manutencao/{id}` | Todos (o motorista não vê o custo) |
| GET | `/manutencao/resumo` | Gestão — atrasadas, vencendo e as mais urgentes |
| GET | `/manutencao/ultima?veiculoId=&tipoManutencaoId=` | Gestão — km e data da última execução, ou nulo |
| GET | `/manutencao/exportar?veiculoId=&status=&situacao=&de=&ate=&semCusto=` | Gestão — planilha `.xlsx` |
| POST · PUT | `/manutencao`, `/manutencao/{id}/concluir`, `/manutencao/{id}/conclusao` | Admin, Supervisor |
| GET | `/manutencao/lote/previa?tipoManutencaoId=` | Admin, Supervisor — última execução e pendentes de cada veículo ativo |
| POST | `/manutencao/lote`, `/manutencao/lote/realizadas` | Admin, Supervisor |
| GET | `/categoriaveiculo?apenasAtivos=` | Gestão |
| POST · PUT · DELETE | `/categoriaveiculo` | Admin, Supervisor — em uso, a exclusão é 422 |
| GET | `/tipomanutencao?apenasAtivos=` | Gestão |
| POST · PUT | `/tipomanutencao` | Admin, Supervisor |

### Abastecimento, despesas e custos

| Método | Rota | Acesso |
| :---- | :---- | :---- |
| GET · POST · PUT | `/abastecimento`, `/abastecimento/{id}` | Todos (o motorista só o dele; o valor é calculado pelo servidor) |
| GET | `/abastecimento/resumo`, `/abastecimento/anterior` | Todos (mesmo recorte) |
| GET | `/abastecimento/conferencia?veiculoId=&odometro=&litros=&data=` | Todos — avisos do que está sendo digitado |
| GET | `/abastecimento?aConferir=true` | Gestão — só os que têm aviso e não foram conferidos |
| POST | `/abastecimento/{id}/conferir` | Admin, Supervisor |
| GET | `/tipocombustivel`, `/posto` | Todos (o motorista precisa para lançar) |
| POST · PUT | `/tipocombustivel`, `/posto` | Admin, Supervisor |
| GET · POST · PUT | `/despesa`, `/despesa/{id}`, `/despesa/resumo` | Gestão |
| GET | `/tipodespesa` | Gestão |
| POST · PUT | `/tipodespesa` | Admin, Supervisor |
| GET | `/custo?veiculoId=&categoriaVeiculoId=&motoristaId=&origem=&de=&ate=` | Gestão |
| GET | `/custo/resumo` | Gestão — totais por origem, por veículo (R$/km, km/l) e por mês |
| GET | `/custo/conferencia` | Gestão — o que falta nos números do resumo, com o mesmo filtro |
| GET | `/indicador/manutencao?ano=&mes=` | Gestão — percentual de manutenções no prazo, meta, mês anterior e registros da conta |
| GET | `/indicador/km-sem-rota?ano=&mes=` | Gestão — percentual do km rodado sem rota e sem explicação |
| GET | `/indicador/combustivel?ano=&mes=` | Gestão — quanto foi pago acima do posto mais barato, por combustível e posto, e o rendimento de cada posto em seis meses |
| GET | `/indicador/uso?ano=&mes=` | Gestão — dias com rota sobre dias úteis, por veículo |
| GET | `/indicador/custo-por-km?ano=&mes=` | Gestão — R$/km de três meses contra a média da categoria |
| PUT | `/indicador/metas` | Admin — altera as cinco metas da empresa |
| GET | `/custo/exportar`, `/abastecimento/exportar`, `/despesa/exportar` | Gestão — planilha `.xlsx` com os filtros da listagem, sem paginação. Acima de 10.000 linhas, 422 |

### Importação

| Método | Rota | Acesso |
| :---- | :---- | :---- |
| GET | `/importacao/modelo` | Admin, Supervisor — modelo `.xlsx` |
| POST | `/importacao/conferir` | Admin, Supervisor — `{ "arquivo": "<base64>" }`; devolve a situação de cada linha, sem gravar. 10 req/min por IP |
| POST | `/importacao` | Admin, Supervisor — o mesmo corpo; grava tudo ou nada. Motoristas só são convidados pelo Admin |

### Exclusão, auditoria e saúde

| Método | Rota | Acesso |
| :---- | :---- | :---- |
| DELETE | `/{recurso}/{id}` | Admin, Supervisor (exclusão acompanha edição). `/convite/{id}` é só Admin. Não existe exclusão de usuário |
| GET | `/auditoria?entidade=&acao=&usuarioId=&de=&ate=` | Admin — somente leitura |
| GET | `/health`, `/health/detail` | Aberto |

## Transições de estado

Mudar o estado de um registro é uma ação própria, não um `PUT`, porque ela tem efeitos colaterais:

| Ação | Efeito |
| :---- | :---- |
| `POST /rota/{id}/encerrar` `{ kmFinal, dataFim? }` | Calcula o km percorrido, avança o odômetro e atualiza último motorista e última viagem do veículo |
| `POST /manutencao/{id}/concluir` `{ quilometragemRealizada, dataRealizacao, custo?, observacao?, proxima? }` | Marca como realizada e avança o odômetro se for o caso. Com `proxima: { quilometragemPrevista?, dataPrevista? }`, agenda a seguinte na mesma operação |
| `PUT /manutencao/{id}/conclusao` com o mesmo corpo | Corrige uma manutenção já concluída; veículo e tipo não mudam, e o odômetro só avança |
| `POST /manutencao/lote` `{ tipoManutencaoId, dataPrevista?, observacao?, itens: [{ veiculoId, quilometragemPrevista? }] }` | Agenda a mesma manutenção em até 200 veículos; se um for recusado, nenhum é gravado |
| `POST /manutencao/lote/realizadas` `{ tipoManutencaoId, dataRealizacao, valorTotal?, observacao?, itens: [{ veiculoId, quilometragemRealizada, manutencaoId?, proxima? }] }` | Registra a manutenção já feita em vários veículos: conclui a pendente indicada em `manutencaoId` ou cria a realizada, divide `valorTotal` em partes iguais e avança os odômetros |

O `PUT` dessas entidades não aceita os campos de estado (`ativo`, `dataFim`, `status`).

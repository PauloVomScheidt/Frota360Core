# ADR-015 — Exportação em Excel no servidor

**Situação:** Aceita · **Data:** 23/12/2026

## Contexto

Quem presta contas ao financeiro precisa de custos, abastecimentos, despesas e manutenções em planilha. As listas são paginadas no servidor, com teto de 100 por página, então o navegador nunca tem o filtro inteiro. A API roda em container com memória limitada ([ADR-007](ADR-007-EC2-com-Docker-Compose)).

## Decisão

* **A API gera o `.xlsx`** em `GET /{recurso}/exportar`, reusando a consulta e os filtros da listagem, só para a gestão.
* **Open XML SDK** (`DocumentFormat.OpenXml`, da Microsoft, licença MIT), escrevendo a planilha em fluxo. Datas e valores saem com tipo de verdade, prontos para somar e filtrar.
* **Teto de 10.000 linhas.** Acima dele a API recusa e pede um período menor.

## Consequências

* O arquivo bate com a tela: mesma consulta, mesma empresa, mesmos filtros.
* O teto evita que uma exportação sem filtro ocupe a memória da instância. Quem tem mais dados exporta por período.
* O SDK é de baixo nível: estilos e larguras são escritos à mão, concentrados em `GeradorDePlanilha`.
* É a única resposta de sucesso da API fora do envelope `ApiResponse`.

## Alternativas consideradas

* **ClosedXML**: mais simples de usar, mas monta a planilha inteira na memória e depende de fontes instaladas para medir colunas.
* **CSV**: dispensa biblioteca, mas o Excel em português erra separador, acento e data, e o pedido era Excel.
* **Gerar no navegador**: exigiria buscar todas as páginas e levaria uma biblioteca grande ao front.

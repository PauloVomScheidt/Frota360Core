# ADR-013 — Novo design system, com modo claro e escuro

**Situação:** Aceita · **Data:** 22/12/2026

## Contexto

O front usava um visual de arestas retas e réguas grossas, com a landing em uma linguagem diferente da do painel. O texto secundário tinha contraste de 3,96 sobre o fundo, abaixo do mínimo de 4,5 da WCAG AA, e havia textos de 11px. Não existia modo escuro, e no celular o menu lateral ocupava o espaço do conteúdo.

O dashboard também não colocava a manutenção em primeiro lugar, embora a preventiva por quilometragem seja o centro do produto.

## Decisão

* **Uma linguagem só** para painel, telas de acesso e landing: fundo cinza, painel branco, blocos e cards com cantos arredondados, sem sombra. Fonte Instrument Sans, com IBM Plex Mono nas placas.
* **Tudo sai de tokens CSS** em `design-system.css`. Nenhuma cor é escrita em componente.
* **O modo escuro troca os valores dos tokens** quando o `<html>` tem `data-tema="escuro"`. O padrão é o claro, a escolha fica no navegador da pessoa e é aplicada antes da primeira pintura.
* **O menu vira gaveta** abaixo de 900px.
* **A manutenção passa a ser o bloco principal do dashboard**, ordenada por urgência.
* **Nada muda na API**: endpoints, papéis e regras de negócio são os mesmos.

## Consequências

* Tela nova nasce com os dois modos, desde que use os tokens. Uma cor fixa passa nos testes e só aparece quebrada no modo escuro, então a conferência visual nos dois modos é obrigatória.
* O texto secundário passa do contraste mínimo.
* Os cinco significados de cor de situação continuam iguais; mudou a forma da etiqueta.
* A ordem por urgência é feita no front, sobre até 100 pendências, porque a API ordena por quilometragem prevista. Se uma frota passar disso com frequência, vale um parâmetro no endpoint.
* O Google Maps não lê variáveis CSS: as cores do traçado são lidas dos tokens em tempo de execução.

## Alternativas consideradas

* **Biblioteca de componentes (MUI, shadcn/ui)**: traria componentes prontos, mas exigiria reescrever todas as telas e formulários que já usam `<dialog>` nativo e classes próprias.
* **Seguir o tema do sistema operacional**: evitaria o botão, mas mudaria a aparência de quem já usa o sistema sem que a pessoa pedisse.
* **Entregar em seis PRs**: reduziria o tamanho da revisão, mas todo merge na `main` vai para produção, e as etapas intermediárias publicariam dois visuais misturados.

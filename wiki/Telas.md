# Telas

O front tem duas faces: o **painel de gestão** (Admin, Supervisor, Operador), que abre no dashboard, e a **operação do motorista**, que abre em "Minhas rotas". Uma pessoa nunca vê as duas.

Todas as telas têm modo claro e escuro, escolhido no topo da página. No painel, o menu se divide em Operação, Financeiro, Parametrização e Controle, e vira gaveta no celular; o botão "Lançar" abre direto o cadastro de rota, abastecimento, despesa ou manutenção, conforme o papel.

## Mapa de telas

| Rota | Tela | Quem acessa |
| :---- | :---- | :---- |
| `/` | Página de apresentação | Público |
| `/login` | Entrar | Público |
| `/esqueci-senha` | Pedir redefinição de senha | Público |
| `/redefinir-senha?token=…` | Nova senha (link do e-mail) | Público |
| `/convite?token=…` | Aceite de convite (link do e-mail) | Público |
| `/dashboard` | Visão geral da frota | Gestão |
| `/motoristas` | Motoristas | Gestão |
| `/veiculos` | Veículos | Todos — o motorista só consulta |
| `/veiculos/:id/dossie` | Dossiê do veículo, para salvar em PDF | Gestão |
| `/rotas` | Rotas | Gestão |
| `/manutencoes` | Manutenções | Todos — o motorista só consulta, sem custo |
| `/abastecimentos` | Abastecimentos | Todos — o motorista vê só os dele |
| `/despesas` | Despesas | Gestão |
| `/documentos` | Documentos | Gestão — cadastro só Admin e Supervisor |
| `/custos` | Custos, com os pontos para conferir | Gestão |
| `/indicadores` | Indicadores: painel com cinco cartões | Gestão (as metas são só do Admin) |
| `/indicadores/manutencao`, `/combustivel`, `/uso` e `/custo-por-km` | Detalhe de cada indicador | Gestão |
| `/minhas-rotas` | Minhas rotas | Motorista |
| `/categorias-veiculo`, `/tipos-manutencao`, `/tipos-despesa`, `/tipos-combustivel`, `/postos` | Catálogos | Admin e Supervisor |
| `/importar` | Importar planilha | Admin e Supervisor |
| `/usuarios`, `/convites`, `/auditoria` | Administração | Admin |
| `/perfil` | Meu cadastro e troca de senha | Todos |

Os botões de cada tela aparecem conforme o papel, mas quem decide é a API: uma ação fora do papel responde 403 mesmo que alguém a dispare por fora da interface.

```mermaid
flowchart LR
    subgraph Publico[Público]
        L[Landing] --> LG[Login]
        LG --> ES[Esqueci a senha] --> RS[Redefinir senha]
        CV[Aceite de convite]
    end
    subgraph Gestao[Admin · Supervisor · Operador]
        D[Dashboard] --> MO[Motoristas]
        D --> VE[Veículos]
        D --> RO[Rotas]
        D --> MA[Manutenções]
        D --> AB[Abastecimentos]
        D --> DE[Despesas]
        D --> DO[Documentos]
        D --> CU[Custos]
        D --> CAT[Catálogos]
        D --> IMP[Importar planilha — Admin e Supervisor]
        D --> ADM[Usuários · Convites · Auditoria — só Admin]
    end
    subgraph Mot[Motorista]
        MR[Minhas rotas] --> AB2[Abastecimentos]
        MR --> VE2[Veículos — leitura]
        MR --> MA2[Manutenções — leitura]
    end
    LG --> D
    LG --> MR
    CV --> D
    CV --> MR
    PF[Perfil — todos os papéis]
```

## Capturas

As capturas usam a base de desenvolvimento, por isso alguns números (odômetro, consumo) não são realistas.

### Login
A entrada é por convite; não há cadastro aberto.

![Login](imagens/login.png)

### Dashboard
Custo, frota e km do mês no topo; logo abaixo, a fila de manutenção, da mais urgente para a menos. Em seguida, o custo dos últimos seis meses e as rotas em andamento.

![Dashboard](imagens/dashboard.png)

### Rotas
Partida e chegada, motorista, veículo, odômetro inicial e final, situação e o botão de encerrar. Quando um veículo andou sem rota registrada, uma faixa no topo mostra quantos km faltam conferir, e a aba "Km sem rota" reúne os intervalos para explicar e os já explicados.

![Rotas](imagens/rotas.png)

### Manutenções
A fila das pendentes, da mais urgente para a menos, com o quanto falta calculado a partir do odômetro atual do veículo; o histórico das concluídas; e o custo de manutenção por mês e por veículo. "Lançar em lote" agenda ou registra a mesma manutenção em vários veículos de uma vez.

![Manutenções](imagens/manutencoes.png)

### Abastecimentos
Apontamento fiscal: combustível, posto, litros, R$/l, odômetro e nota fiscal, com quem é o dono do gasto e quem lançou. O lançamento fora do padrão recebe um aviso no formulário e a etiqueta "Confira" na lista, até a gestão marcá-lo como conferido.

![Abastecimentos](imagens/abastecimentos.png)

### Custos
Combustível, manutenção e despesas consolidados, com R$/km e km/l, a evolução por mês e o total por veículo.

![Custos](imagens/custos.png)

### Importar planilha
Baixa o modelo, confere o arquivo preenchido e mostra, linha a linha, o que é novo, o que já existe e o que precisa ser corrigido. Só grava quando não há erro.

### Auditoria
Trilha somente leitura de tudo o que foi alterado na empresa.

![Auditoria](imagens/auditoria.png)

### Minhas rotas (motorista)
A rota em andamento com os atalhos de abastecer e encerrar, o resumo do mês e o histórico.

![Minhas rotas](imagens/minhas-rotas.png)

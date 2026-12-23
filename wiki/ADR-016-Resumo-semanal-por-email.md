# ADR-016 — Resumo semanal por e-mail, agendado na própria API

**Situação:** Aceita · **Data:** 23/12/2026

## Contexto

Os alertas de manutenção só apareciam para quem abria o sistema. A gestão precisa ser avisada mesmo sem entrar. A produção é uma única instância, com uma réplica da API ([ADR-007](ADR-007-EC2-com-Docker-Compose)), e o e-mail já sai pelo Resend.

## Decisão

* **O agendador é um `BackgroundService` da API.** Ele acorda a cada 15 minutos e, na segunda-feira a partir das 7h, envia o que faltar.
* **A semana de cada usuário é reservada no banco antes do envio**, com índice único em `(UsuarioId, Semana)`.
* **A reserva só é desfeita se o Resend recusar o envio.** Sem resposta, o e-mail pode ter saído, então não é repetido.
* **Recebem Admin e Supervisor ativos**, que podem desligar no perfil. Sem manutenção ou documento vencido ou vencendo, nada é enviado.
* **O e-mail não leva custo nem nome de motorista**, e os documentos vão só em contagem por tipo ("CNH: 2 vencendo"), porque passa por um operador fora do Brasil ([Segurança e LGPD](Seguranca-e-LGPD)).

## Consequências

* Deploy ou queda às 7h não perde o envio: o ciclo seguinte completa.
* Ninguém recebe duas vezes, mesmo que um dia haja duas réplicas da API.
* Em troca, uma falha entre a reserva e o envio deixa aquele usuário sem o resumo da semana. O aviso continua no dashboard.
* Se a API ficar fora do ar a segunda-feira inteira, a semana passa sem resumo.
* O envio divide a cota do Resend com convites e redefinição de senha. Perto de 100 destinatários, é preciso mudar de plano.

## Alternativas consideradas

* **Agendamento na instância (systemd), como o backup**: exigiria um endpoint interno protegido e mais uma peça para o deploy instalar.
* **Hangfire ou Quartz**: trazem tabelas, painel e dependência para uma tarefa por semana.
* **Aviso a cada manutenção que entra na faixa**: vira ruído numa frota grande, e o resumo já traz as mais urgentes.

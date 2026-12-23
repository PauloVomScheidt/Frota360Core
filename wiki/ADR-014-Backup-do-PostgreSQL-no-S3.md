# ADR-014 — Backup do PostgreSQL no S3 a cada 6 horas

**Situação:** Aceita · **Data:** 23/12/2026

## Contexto

O banco roda em container numa instância única ([ADR-007](ADR-007-EC2-com-Docker-Compose)), sem réplica nem snapshot automático. Perder o volume, ou apagar dados por engano, seria irreversível. A hospedagem ainda pode mudar, então a solução não deveria prender o sistema à AWS.

## Decisão

* **`pg_dump` a cada 6 horas** (0h, 6h, 12h e 18h), agendado por um timer do systemd na instância. Se a máquina estiver desligada no horário, o backup roda quando ela ligar.
* **As cópias vão para um bucket S3 próprio**, privado, criptografado e versionado, em São Paulo, e expiram em 30 dias.
* **A instância só grava.** A role dela não lê, não lista e não apaga backups: quem invadir o servidor não alcança as cópias já feitas.
* **Falha vira alerta.** Cada backup concluído envia uma métrica ao Grafana; 7 horas sem nenhuma disparam o e-mail. Assim o alerta cobre também a máquina parada e o agendamento quebrado.
* **O deploy instala o script e o agendamento**, então uma instância nova já nasce com backup.

## Consequências

* Uma falha total perde no máximo cerca de 6 horas de lançamentos.
* O custo é de centavos por mês com o banco no tamanho atual (dump de 175 KB).
* Restaurar exige alguém com acesso à conta AWS, porque a instância não lê o bucket. O roteiro está em `docs/deploy.md`.
* Dados excluídos do sistema permanecem nos backups por até 37 dias ([Segurança e LGPD](Seguranca-e-LGPD)).
* A restauração foi testada em 23/12/2026, num PostgreSQL descartável, com contagens iguais às de produção nas 14 tabelas.

## Alternativas consideradas

* **Snapshot do disco (EBS)**: copia a máquina inteira, só restaura na AWS e não serve para recuperar uma tabela.
* **RDS com backup gerenciado**: permite voltar a qualquer minuto, mas custa mais do que toda a hospedagem atual.
* **Arquivamento contínuo (WAL)**: reduziria a perda a minutos, com mais peças para operar do que o volume atual justifica.

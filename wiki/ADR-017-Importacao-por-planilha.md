# ADR-017 — Importação por planilha, com conferência e leitura própria do arquivo

**Situação:** Aceita · **Data:** 29/12/2026

## Contexto

Quem começa a usar o sistema já tem a frota numa planilha, e digitar tudo de novo atrasa a entrada. Importar significa aceitar um arquivo vindo de fora: ele pode ter erros de digitação, mas também pode ser montado para derrubar a API ou ler arquivos do servidor. Ser um sistema fechado não resolve, porque uma conta pode ser roubada e um usuário legítimo pode repassar um arquivo que não conferiu.

## Decisão

* **O sistema fornece o modelo**, e o usuário envia o arquivo duas vezes sem perceber: uma para conferir, outra para gravar. A API refaz toda a conferência na gravação e não guarda nada entre as duas.
* **Uma linha com erro barra a planilha inteira.** Veículos e manutenções são gravados numa única transação.
* **O que já existe é ignorado**, então importar de novo não duplica.
* **Motorista entra por convite**, depois da gravação e só pelo Admin. O e-mail que falhar é listado, e o convite dele é removido.
* **O `.xlsx` é lido com `ZipArchive` e `XmlReader`, em fluxo, e não com o Open XML SDK**, usado só para escrever ([ADR-015](ADR-015-Exportacao-em-Excel-no-servidor)). O SDK monta a árvore do XML por recursão, e um arquivo com milhares de elementos aninhados derrubaria o processo.
* **O arquivo nunca vai ao disco**, e viaja em base64 dentro de JSON, o que impede o envio por um formulário de outro site.

As proteções estão em [Segurança e LGPD](Seguranca-e-LGPD#importação-de-planilha).

## Consequências

* A leitura cobre só o que o modelo usa: texto, número e data. Fórmula, macro e arquivo com senha são recusados com uma mensagem clara.
* Uma planilha grande com um único erro não entra pela metade: é preciso corrigir e reenviar.
* Convites dividem a cota diária do Resend, por isso o limite de 50 por planilha.

## Alternativas consideradas

* **Gravar as linhas certas e devolver as erradas**: deixa a frota pela metade e obriga a montar outra planilha com o que faltou.
* **Guardar o arquivo entre a conferência e a gravação**: exigiria armazenamento, expiração e limpeza.
* **CSV**: sem abas nem tipos, e com problemas de separador e acentuação no Excel em português.
* **Ler no navegador e enviar as linhas**: a API teria de validar tudo do mesmo jeito, e o front ganharia uma biblioteca de planilhas.

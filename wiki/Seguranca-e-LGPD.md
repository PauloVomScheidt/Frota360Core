# Segurança e LGPD

## Autenticação e sessão

* **Senhas com BCrypt.** Tokens de convite, redefinição de senha e refresh são guardados apenas como hash.
* **Sessão em cookies `HttpOnly; Secure; SameSite=None`**: JWT de 1 hora e refresh token de 7 dias, rotacionado a cada uso. O JavaScript do front nunca lê o token ([ADR-004](ADR-004-Sessao-em-cookie-HttpOnly)).
* **Sem cadastro aberto.** A conta nasce de um convite do Admin, válido por 7 dias e de uso único.
* **Revogação** do refresh token no logout, na redefinição de senha, na troca de papel e na desativação.
* **Recuperação de senha neutra**: a resposta é a mesma exista ou não o e-mail.
* **Rate limit por IP**: 10 requisições por minuto nas rotas de autenticação e convite, 30 na renovação de sessão, 10 na importação de planilha e 200 no geral. O limite de um IP não afeta os outros.

## Autorização

| Camada | Controle |
| :---- | :---- |
| Papel | `[Authorize(Roles = ...)]` em cada ação: Admin, Supervisor, Operador, Motorista ([Requisitos](Requisitos#papéis)) |
| Empresa | O `EmpresaId` vem só do token e filtra toda consulta; id de outra empresa "não existe" ([ADR-002](ADR-002-Multi-tenant-por-claim)) |
| Dono do registro | O motorista só alcança as próprias rotas e abastecimentos; o resto responde 404 ([ADR-003](ADR-003-Motorista-e-um-Usuario)) |
| Interface | `pode.*` esconde o que o papel não pode usar — só conveniência; quem decide é a API |

## OWASP Top 10

| Risco | Mitigação |
| :---- | :---- |
| A01 Broken Access Control | Papel por ação, escopo por empresa em toda consulta, recorte por dono para o motorista |
| A02 Cryptographic Failures | BCrypt; tokens só como hash; JWT HMAC-SHA256 com chave de 32+ caracteres; TLS em todo tráfego externo |
| A03 Injection | EF Core com consultas parametrizadas; nenhum SQL concatenado |
| A04 Insecure Design | Valores derivados calculados no servidor (valor do abastecimento, km percorrido, situação da manutenção); trava de plausibilidade no traçado vindo do cliente |
| A05 Security Misconfiguration | Segredos só por variável de ambiente; a API não inicia sem a configuração obrigatória; Scalar e OpenAPI desligados em produção; só 80 e 443 expostas |
| A06 Vulnerable Components | Análise do SonarCloud em todo PR; `npm ci --ignore-scripts`; actions fixadas por SHA |
| A07 Authentication Failures | Rate limit na autenticação; JWT curto com `jti`; refresh rotacionado e revogável |
| A08 Integrity Failures | Imagem multi-stage com base oficial da Microsoft; container sem privilégio; o CI prova que segredos não entram na imagem |
| A09 Logging Failures | Serilog estruturado; auditoria de toda escrita com autor e IP; métricas, traces e logs por OpenTelemetry ([Monitoramento](Monitoramento)) |
| A10 SSRF | A API só chama hosts fixos (Google, Resend); o cálculo de trajeto recebe apenas coordenadas numéricas validadas |

## Importação de planilha

O arquivo enviado é tratado como hostil, mesmo vindo de um usuário autenticado ([ADR-017](ADR-017-Importacao-por-planilha)).

| Risco | Proteção |
| :---- | :---- |
| Arquivo gigante ou bomba de compactação | 2 MB no envio e 10 MB descompactados, contados durante a leitura |
| XML que lê arquivos do servidor (XXE) ou se expande | DTD proibido e nenhuma referência externa resolvida |
| XML aninhado para derrubar o processo | Leitura em fluxo, sem montar a árvore |
| Macro, fórmula ou arquivo disfarçado de planilha | Recusados; o conteúdo é conferido, não só a extensão |
| Texto malicioso nas células | Passa pelas validações do cadastro e é exibido sempre como texto |
| Envio disparado por outro site | O corpo é JSON; formulário comum é recusado |
| Acesso a dados de outra empresa | A empresa vem da sessão, nunca do arquivo |
| Abuso por repetição | 10 envios por minuto por IP, 1.000 linhas por aba e 50 convites por planilha |

O arquivo é lido em memória e descartado. O que foi criado fica na auditoria, com autor e IP.

## Dados em trânsito e infraestrutura

* HTTPS obrigatório: o Caddy termina o TLS com certificado automático do Let's Encrypt.
* Banco e API conversam pela rede interna do Docker; o banco não tem porta exposta.
* Os cabeçalhos `X-Forwarded-*` só são aceitos vindos da sub-rede do Compose, o que impede forjar o IP gravado na auditoria.
* Erros nunca expõem stack trace ou detalhe de infraestrutura: o `ExceptionMiddleware` devolve mensagens fixas para 400, 401 e 500.
* Nenhum segredo é versionado: `appsettings` de ambiente e `.env` ficam fora do git e da imagem.

## LGPD

### Dados pessoais tratados

| Onde | Dados |
| :---- | :---- |
| Usuários (gestão e motoristas) | Nome, e-mail, senha (hash), papel, CPF (opcional), data de nascimento (opcional) |
| Convites | E-mail do convidado e nome, quando vem de planilha |
| Auditoria | Nome, e-mail, papel e IP de quem executou a ação |
| Rotas | Endereços e coordenadas de partida e chegada, com data e hora, ligados ao motorista |
| Documentos | Validade da CNH do motorista e de outros documentos dele, sem número nem categoria |
| Abastecimentos e despesas | Vínculo do gasto ao motorista; data e hora da infração, na multa (opcional); nome do frentista (opcional) |

**Finalidade e base legal:** operação da gestão de frota, com base no legítimo interesse do controlador — a empresa cliente (Art. 7º, IX). O Frota360 atua como operador.

**Minimização:** CPF e nascimento são opcionais; da CNH se guarda só a validade, que o titular vê no próprio perfil; todo e-mail que aparece num log sai mascarado (`p***@dominio.com`); o motorista não vê valores de custo; o e-mail do convite não carrega id de empresa nem quem convidou.

### Compartilhamento e transferência internacional

| Operador | Recebe | Para quê |
| :---- | :---- | :---- |
| Google (Maps Platform) | Endereços e coordenadas das rotas | Autocomplete, mapa e cálculo de trajeto |
| Resend | E-mail do destinatário e o link; no resumo semanal, também o nome do destinatário, a empresa e a placa, o nome e a manutenção dos veículos, e a contagem de documentos por tipo, sem nomes | Convite, redefinição de senha e resumo semanal |
| AWS (sa-east-1) | Todos os dados | Hospedagem no Brasil |
| Grafana Labs (Grafana Cloud, região sa-east-1) | Métricas, traces e logs técnicos, com o e-mail mascarado (`p***@dominio.com`) e sem os links de convite e reset | Monitoramento ([ADR-011](ADR-011-Observabilidade-com-OpenTelemetry)) |

Google e Resend processam fora do Brasil (Art. 33). A stack do Grafana Cloud fica em São Paulo (sa-east-1), mas a Grafana Labs é estrangeira. Nenhum dos três recebe CPF, data de nascimento ou dado financeiro.

### Retenção

| Dado | Prazo |
| :---- | :---- |
| Trilha de auditoria | 12 meses — ciclo anual de auditoria e princípio da necessidade (Art. 6º, III). O expurgo ainda não está automatizado |
| Backups do banco | 30 dias, mais 7 até a remoção definitiva. Dado excluído do sistema permanece nas cópias até elas expirarem |
| Logs da aplicação | No servidor, volume limitado pela rotação (5 × 10 MB por container); no Grafana Cloud, a retenção do plano gratuito |
| Cadastros e histórico operacional | Enquanto a empresa for cliente |

### Direitos do titular

| Direito | Como exercer |
| :---- | :---- |
| Acesso | Tela **Perfil**, disponível a todos os papéis |
| Correção | Tela **Perfil**: nome, CPF e nascimento. O e-mail, por ser a chave de login, é corrigido por solicitação ao controlador |
| Eliminação | O usuário é desativado (não excluído, para preservar o histórico de rotas e gastos); os dados pessoais são anonimizados sob solicitação formal |
| Portabilidade | Exportação em JSON pela API, sob solicitação |

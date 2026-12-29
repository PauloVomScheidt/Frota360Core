<#
.SYNOPSIS
    Popula uma empresa vazia com uma massa de dados de demonstração, pela API pública.

.DESCRIPTION
    Entra como o Admin de uma empresa já provisionada e simula alguns meses de operação de
    uma transportadora da Grande Florianópolis: frota de 10 veículos, 7 motoristas e 1
    supervisor, rotas diárias, abastecimentos tanque a tanque, manutenções preventivas e
    despesas avulsas. Termina com duas rotas abertas, manutenções atrasadas e vencendo,
    para o dashboard ter o que mostrar.

    Tudo passa pelos endpoints, então as regras de negócio valem como em qualquer
    lançamento: o odômetro só avança, o valor do abastecimento é calculado no servidor e
    cada escrita fica na auditoria em nome do Admin.

    Os convites disparam e-mail de verdade. Por isso os usuários são derivados de um
    e-mail que você controla, com subendereçamento: fulano@gmail.com vira
    fulano+motorista1@gmail.com, e todos chegam na sua caixa.

    A simulação usa semente fixa: a mesma semente gera sempre os mesmos dados.
    Use -Simular antes para ver o volume sem tocar na API.

.PARAMETER ApiUrl
    Base da API. Produção: https://api.frota360app.com.br/api/v1

.PARAMETER EmailAdmin
    Login do Admin da empresa a popular. A senha é pedida na hora.

.PARAMETER EmailBase
    E-mail que você controla, base dos usuários criados (fulano+motorista1@gmail.com).

.PARAMETER Meses
    Meses de histórico até ontem. Padrão 4.

.PARAMETER SenhaAdmin
    Opcional. Sem ela, a senha é pedida na hora.

.PARAMETER SenhaUsuarios
    Opcional. Senha dos usuários criados; sem ela, é pedida na hora.

.PARAMETER Confirmar
    Pula a confirmação final (para execução sem terminal interativo).

.PARAMETER Continuar
    Retoma uma empresa já populada por este script: encerra as rotas que ficaram abertas e
    simula do dia da última rota até hoje, partindo do odômetro, do tanque e das
    preventivas que estão no banco. Não cria usuários nem veículos e dispensa -EmailBase.
    Com -Simular, lê a API mas não grava nada.

.PARAMETER Desde
    Só com -Continuar: força o dia inicial, quando já existe rota lançada hoje.

.PARAMETER Simular
    Só calcula e mostra quantos lançamentos seriam feitos, sem gravar nada.

.EXAMPLE
    ./scripts/seed-demo.ps1 -Simular

.EXAMPLE
    ./scripts/seed-demo.ps1 -EmailAdmin admin@dev.com -EmailBase fulano@gmail.com

.EXAMPLE
    ./scripts/seed-demo.ps1 -ApiUrl https://api.frota360app.com.br/api/v1 -EmailAdmin voce@empresa.com -EmailBase fulano@gmail.com

.EXAMPLE
    ./scripts/seed-demo.ps1 -ApiUrl https://api.frota360app.com.br/api/v1 -EmailAdmin voce@empresa.com -Continuar
#>
[CmdletBinding()]
param(
    [string] $ApiUrl = 'https://localhost:7271/api/v1',
    [string] $EmailAdmin,
    [string] $EmailBase,
    [ValidateRange(1, 12)] [int] $Meses = 4,
    [int]    $Semente = 360,
    [Security.SecureString] $SenhaAdmin,
    [Security.SecureString] $SenhaUsuarios,
    [switch] $Continuar,
    [Nullable[DateTime]] $Desde,
    [switch] $Simular,
    [switch] $Confirmar
)

$ErrorActionPreference = 'Stop'

# Arquivo salvo em UTF-8 com BOM: sem o BOM o Windows PowerShell 5.1 lê como ANSI e os
# acentos dos nomes viram lixo no banco.

function Passo($texto) { Write-Host "`n$texto" -ForegroundColor Cyan }
function Ok($texto)    { Write-Host "    $texto" -ForegroundColor Green }
function Nota($texto)  { Write-Host "    $texto" -ForegroundColor DarkGray }

$semApi = $Simular -and -not $Continuar
if ($Desde -and -not $Continuar) { throw '-Desde só vale com -Continuar.' }

if (-not $semApi) {
    if (-not $EmailAdmin) { throw 'Informe -EmailAdmin (ou use -Simular).' }
    if (-not $Continuar -and $EmailBase -notmatch '^[^@\s]+@[^@\s]+$') { throw 'Informe -EmailBase com um e-mail válido que você controla.' }
}

if ($ApiUrl -like 'https://localhost*' -and -not ('TrustLocalDevCert' -as [type])) {
    Add-Type -TypeDefinition @'
using System.Net;
public static class TrustLocalDevCert {
    public static void Ativar() {
        ServicePointManager.ServerCertificateValidationCallback += (s, c, ch, e) => true;
    }
}
'@
    [TrustLocalDevCert]::Ativar()
}
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.Web

# ============================================================================
# Cliente HTTP
# ============================================================================

$script:token = $null
$script:ultimaChamada = [DateTime]::MinValue
$script:chamadas = 0
$script:idFalso = 0

function Get-MensagemDeErro($erro) {
    $bruto = $erro.ErrorDetails.Message
    if (-not $bruto -and $erro.Exception.Response) {
        try {
            $stream = $erro.Exception.Response.GetResponseStream()
            $stream.Position = 0
            $leitor = New-Object System.IO.StreamReader($stream, [Text.Encoding]::UTF8)
            $bruto = $leitor.ReadToEnd()
            $leitor.Dispose()
        } catch { }
    }
    if (-not $bruto) { return $erro.Exception.Message }
    try {
        $j = $bruto | ConvertFrom-Json
        $msg = $j.mensagem
        if ($j.erros) { $msg = $msg + ' (' + ($j.erros -join '; ') + ')' }
        return $msg
    } catch { return $bruto }
}

function Get-Status($erro) {
    if ($erro.Exception.Response) { return [int]$erro.Exception.Response.StatusCode }
    return 0
}

function Ler-Corpo($resposta) {
    $texto = [Text.Encoding]::UTF8.GetString($resposta.RawContentStream.ToArray())
    if (-not $texto) { return $null }
    return $texto | ConvertFrom-Json
}

# O limite global da API é 200 req/min por IP; 320 ms entre chamadas fica abaixo dele.
# Login e aceite de convite caem no limite "auth" (10/min): o 429 espera a janela virar.
function Enviar([string] $metodo, [string] $caminho, $corpo, [bool] $autenticado) {
    for ($tentativa = 1; ; $tentativa++) {
        $espera = 320 - ((Get-Date) - $script:ultimaChamada).TotalMilliseconds
        if ($espera -gt 0) { Start-Sleep -Milliseconds ([int]$espera) }
        $script:ultimaChamada = Get-Date

        $p = @{ Method = $metodo; Uri = "$ApiUrl$caminho"; UseBasicParsing = $true }
        if ($autenticado) { $p.Headers = @{ Authorization = "Bearer $script:token" } }
        if ($null -ne $corpo) {
            $p.ContentType = 'application/json; charset=utf-8'
            $p.Body = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json $corpo -Depth 6 -Compress))
        }

        try {
            $resposta = Invoke-WebRequest @p
            $script:chamadas++
            return $resposta
        } catch {
            $status = Get-Status $_
            if ($status -eq 429 -and $tentativa -le 6) {
                Nota 'limite de requisições da API atingido - aguardando 61s'
                Start-Sleep -Seconds 61
                continue
            }
            if ($status -eq 401 -and $autenticado -and $tentativa -eq 1) {
                Entrar | Out-Null
                continue
            }
            $erro = New-Object Exception("$metodo $caminho -> $status`: $(Get-MensagemDeErro $_)")
            $erro.Data['Status'] = $status
            throw $erro
        }
    }
}

function Api([string] $metodo, [string] $caminho, $corpo = $null) {
    if ($semApi -or ($Simular -and $metodo -ne 'Get')) {
        $script:chamadas++
        $script:idFalso++
        return [pscustomobject]@{ id = $script:idFalso }
    }
    (Ler-Corpo (Enviar $metodo $caminho $corpo $true)).dados
}

function Ler-Paginas([string] $caminho, [scriptblock] $parar = { $false }) {
    for ($pagina = 1; ; $pagina++) {
        $dados = Api 'Get' "$caminho&pagina=$pagina&tamanhoPagina=100"
        $itens = @($dados.itens | Where-Object { $_ })
        $itens
        if ($pagina -ge $dados.totalPaginas -or $itens.Count -eq 0 -or (& $parar $itens[-1])) { return }
    }
}

function Entrar {
    $corpo = @{ email = $EmailAdmin; senha = $script:senhaAdminTexto }
    try { $resposta = Enviar 'Post' '/auth/login' $corpo $false }
    catch { throw "Login como $EmailAdmin falhou: $($_.Exception.Message)" }

    $cookies = $resposta.Headers['Set-Cookie'] -join ';'
    if ($cookies -notmatch 'frota360_token=([^;,\s]+)') { throw 'A API não devolveu o cookie de sessão no login.' }
    $script:token = $Matches[1]
    (Ler-Corpo $resposta).dados
}

function Texto-Plano([Security.SecureString] $s) {
    [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s))
}

# ============================================================================
# Aleatoriedade determinística e utilidades
# ============================================================================

$rng = New-Object Random($Semente)
function Sortear([double] $min, [double] $max) { $min + $rng.NextDouble() * ($max - $min) }
function SortearInt([int] $min, [int] $max)     { $rng.Next($min, $max + 1) }
function Chance([double] $p)                    { $rng.NextDouble() -lt $p }
function Escolher($lista)                       { $lista[$rng.Next($lista.Count)] }
function Embaralhar($lista)                     { $lista | Sort-Object { $rng.Next() } }
function Dinheiro([double] $v)                  { [decimal][Math]::Round($v, 2) }
function DataIso([DateTime] $d)                 { $d.ToString('yyyy-MM-ddTHH:mm:ss', [Globalization.CultureInfo]::InvariantCulture) }

function Distancia-Km($a, $b) {
    $r = 6371
    $dLat = ($b.Lat - $a.Lat) * [Math]::PI / 180
    $dLon = ($b.Lon - $a.Lon) * [Math]::PI / 180
    $h = [Math]::Sin($dLat / 2) * [Math]::Sin($dLat / 2) +
         [Math]::Cos($a.Lat * [Math]::PI / 180) * [Math]::Cos($b.Lat * [Math]::PI / 180) *
         [Math]::Sin($dLon / 2) * [Math]::Sin($dLon / 2)
    2 * $r * [Math]::Asin([Math]::Sqrt($h))
}

function Email-Derivado([string] $sufixo) {
    $local, $dominio = $EmailBase -split '@', 2
    "$local+$sufixo@$dominio".ToLowerInvariant()
}

function Nova-Placa {
    $letras = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ'
    -join @(
        $letras[$rng.Next(26)], $letras[$rng.Next(26)], $letras[$rng.Next(26)],
        $rng.Next(10), $letras[$rng.Next(26)], $rng.Next(10), $rng.Next(10)
    )
}

# ============================================================================
# Cenário
# ============================================================================

$deposito = @{ Endereco = 'Rua Gerônimo José Dias, 1200 - Barreiros, São José/SC'; Lat = -27.5765; Lon = -48.6105 }

$locaisUrbanos = @(
    @{ Endereco = 'Av. Beira-Mar Norte, 2500 - Centro, Florianópolis/SC';      Lat = -27.5872; Lon = -48.5470 }
    @{ Endereco = 'Rod. SC-401, 4100 - Saco Grande, Florianópolis/SC';         Lat = -27.5420; Lon = -48.5030 }
    @{ Endereco = 'Av. Madre Benvenuta, 1500 - Trindade, Florianópolis/SC';    Lat = -27.5880; Lon = -48.5150 }
    @{ Endereco = 'Rua Koesa, 300 - Kobrasol, São José/SC';                    Lat = -27.5960; Lon = -48.6160 }
    @{ Endereco = 'Av. Barão do Rio Branco, 900 - Centro, Palhoça/SC';         Lat = -27.6455; Lon = -48.6697 }
    @{ Endereco = 'Rua Getúlio Vargas, 200 - Centro, Biguaçu/SC';              Lat = -27.4940; Lon = -48.6550 }
    @{ Endereco = 'Rod. Admar Gonzaga, 1800 - Itacorubi, Florianópolis/SC';    Lat = -27.5800; Lon = -48.5000 }
    @{ Endereco = 'Av. Pequeno Príncipe, 600 - Campeche, Florianópolis/SC';    Lat = -27.6780; Lon = -48.4870 }
)

# Pracas = praças de pedágio só de ida.
$locaisRegionais = @(
    @{ Endereco = 'Rod. BR-101, km 118 - Cordeiros, Itajaí/SC';               Lat = -26.9100; Lon = -48.6900; Pracas = 1 }
    @{ Endereco = 'Rua XV de Novembro, 800 - Centro, Blumenau/SC';            Lat = -26.9194; Lon = -49.0661; Pracas = 1 }
    @{ Endereco = 'Av. Santos Dumont, 3000 - Zona Industrial, Joinville/SC';  Lat = -26.2650; Lon = -48.8440; Pracas = 2 }
    @{ Endereco = 'Av. Centenário, 1500 - Centro, Criciúma/SC';               Lat = -28.6800; Lon = -49.3700; Pracas = 1 }
    @{ Endereco = 'Rua Coronel Córdova, 400 - Centro, Lages/SC';              Lat = -27.8150; Lon = -50.3260; Pracas = 0 }
    @{ Endereco = 'Rod. BR-277, km 80 - Cidade Industrial, Curitiba/PR';      Lat = -25.4370; Lon = -49.2700; Pracas = 3 }
    @{ Endereco = 'Av. Assis Brasil, 5000 - Sarandi, Porto Alegre/RS';        Lat = -29.9900; Lon = -51.1200; Pracas = 3 }
    @{ Endereco = 'Rua Marechal Deodoro, 300 - Centro, Chapecó/SC';           Lat = -27.1000; Lon = -52.6150; Pracas = 0 }
)

# Kml = consumo médio real; Mult escala os custos de manutenção e despesa.
$frota = @(
    @{ Nome = 'Fiorino Furgão';  Marca = 'Fiat';          Classe = 'leve';   Comb = 'Gasolina comum'; Kml = 11.5; Tanque = 50;  KmIni = 38000;  Eixos = 2; Mult = 1.0 }
    @{ Nome = 'Strada Freedom';  Marca = 'Fiat';          Classe = 'leve';   Comb = 'Etanol';         Kml = 8.6;  Tanque = 55;  KmIni = 21000;  Eixos = 2; Mult = 1.0 }
    @{ Nome = 'Saveiro Robust';  Marca = 'Volkswagen';    Classe = 'leve';   Comb = 'Gasolina comum'; Kml = 11.0; Tanque = 55;  KmIni = 64000;  Eixos = 2; Mult = 1.0 }
    @{ Nome = 'Master Furgão';   Marca = 'Renault';       Classe = 'van';    Comb = 'Diesel S10';     Kml = 9.6;  Tanque = 80;  KmIni = 87000;  Eixos = 2; Mult = 1.5 }
    @{ Nome = 'Sprinter 417';    Marca = 'Mercedes-Benz'; Classe = 'van';    Comb = 'Diesel S10';     Kml = 9.0;  Tanque = 75;  KmIni = 112000; Eixos = 2; Mult = 1.5 }
    @{ Nome = 'Daily 35-160';    Marca = 'Iveco';         Classe = 'van';    Comb = 'Diesel S10';     Kml = 7.8;  Tanque = 90;  KmIni = 54000;  Eixos = 2; Mult = 1.6 }
    @{ Nome = 'Accelo 1017';     Marca = 'Mercedes-Benz'; Classe = 'medio';  Comb = 'Diesel S10';     Kml = 5.6;  Tanque = 150; KmIni = 143000; Eixos = 2; Mult = 2.6 }
    @{ Nome = 'Delivery 11.180'; Marca = 'Volkswagen';    Classe = 'medio';  Comb = 'Diesel S10';     Kml = 5.2;  Tanque = 150; KmIni = 98000;  Eixos = 2; Mult = 2.6 }
    @{ Nome = 'Atego 2430';      Marca = 'Mercedes-Benz'; Classe = 'pesado'; Comb = 'Diesel S10';     Kml = 3.3;  Tanque = 300; KmIni = 231000; Eixos = 3; Mult = 4.0 }
    @{ Nome = 'FH 540';          Marca = 'Volvo';         Classe = 'pesado'; Comb = 'Diesel S10';     Kml = 2.6;  Tanque = 600; KmIni = 318000; Eixos = 6; Mult = 4.5 }
)

$velocidade = @{ leve = 28; van = 35; medio = 55; pesado = 60 }

$nomesMotoristas = @('Carlos Eduardo Souza', 'Mariana Lopes', 'João Pedro Almeida', 'Rafael Costa',
                     'Fernanda Ribeiro', 'Lucas Martins', 'Anderson da Silva')
$nomeSupervisor  = 'Patrícia Moreira'
$frentistas      = @('Jorge', 'Luana', 'Diego', 'Sabrina', 'Marcos', 'Vitória')

$postos = @(
    @{ Nome = 'Auto Posto Kobrasol';     Cidade = 'São José/SC'; Urbano = $true;  Ajuste = 0.00 }
    @{ Nome = 'Posto Via Expressa';      Cidade = 'São José/SC'; Urbano = $true;  Ajuste = 0.06 }
    @{ Nome = 'Posto Trevo de Palhoça';  Cidade = 'Palhoça/SC';  Urbano = $true;  Ajuste = -0.04 }
    @{ Nome = 'Posto Litoral Norte';     Cidade = 'Itajaí/SC';   Urbano = $false; Ajuste = -0.07 }
    @{ Nome = 'Posto Serra Catarinense'; Cidade = 'Lages/SC';    Urbano = $false; Ajuste = 0.09 }
)

$precoBase = @{ 'Diesel S10' = 6.09; 'Gasolina comum' = 6.29; 'Etanol' = 4.19 }

# Intervalo do catálogo padrão; caminhão roda mais entre trocas.
$preventivas = @(
    @{ Tipo = 'Troca de óleo';               Intervalo = 10000; Custo = @(260, 380) }
    @{ Tipo = 'Alinhamento e balanceamento'; Intervalo = 10000; Custo = @(140, 220) }
    @{ Tipo = 'Revisão geral';               Intervalo = 20000; Custo = @(900, 1500) }
    @{ Tipo = 'Troca de pastilhas de freio'; Intervalo = 30000; Custo = @(320, 480) }
)
# Pendências soltas que o retrato final cria; na continuação são concluídas e não se renovam.
$avulsas = @(
    @{ Tipo = 'Troca de filtro de ar'; Intervalo = 0; Custo = @(90, 160) }
    @{ Tipo = 'Troca de pneus';        Intervalo = 0; Custo = @(1400, 2200) }
    @{ Tipo = 'Troca de bateria';      Intervalo = 0; Custo = @(450, 700) }
    @{ Tipo = 'Rodízio de pneus';      Intervalo = 0; Custo = @(80, 130) }
)
$fatorIntervalo = @{ leve = 1.0; van = 1.0; medio = 1.5; pesado = 2.0 }

$categoriaDaClasse = @{ leve = 'Picape e utilitário leve'; van = 'Van e furgão'; medio = 'Caminhão leve ou médio'; pesado = 'Caminhão pesado' }

$multas = @(
    @{ Valor = 130.16; Obs = 'Excesso de velocidade em até 20%' }
    @{ Valor = 195.23; Obs = 'Estacionamento em local proibido' }
    @{ Valor = 293.47; Obs = 'Avanço de sinal vermelho' }
    @{ Valor = 88.38;  Obs = 'Parada em local proibido' }
)

$hoje   = (Get-Date).Date
$inicio = $hoje.AddMonths(-$Meses)
$inicioDosPrecos = $inicio
$ultimoDia = $hoje.AddDays(-1)
$diasDeAtraso = 25
# Os dois veículos que ficam com a preventiva atrasada no fim da simulação.
$veiculosQueAtrasam = @('Saveiro Robust', 'Delivery 11.180')

# ============================================================================
# 1. Sessão e verificação
# ============================================================================

if ($semApi) {
    Passo "SIMULAÇÃO - nenhuma chamada à API será feita ($Meses meses, semente $Semente)"
} else {
    Passo "Entrando como $EmailAdmin em $ApiUrl"
    if (-not $SenhaAdmin) { $SenhaAdmin = Read-Host "Senha de $EmailAdmin" -AsSecureString }
    $script:senhaAdminTexto = Texto-Plano $SenhaAdmin
    $sessao = Entrar
    if ($sessao.role -ne 'Admin') { throw "O usuário $EmailAdmin é $($sessao.role); o script precisa de um Admin." }
    Ok "empresa: $($sessao.nomeEmpresa)"

    $existentes = @(Api 'Get' '/veiculo' | Where-Object { $_ })
    if ($Continuar) {
        $ausentes = @($frota | Where-Object { $existentes.nomeVeiculo -notcontains $_.Nome })
        if ($ausentes.Count -eq $frota.Count) { throw "A empresa '$($sessao.nomeEmpresa)' não foi populada por este script; rode sem -Continuar." }
        foreach ($v in $ausentes) { Nota "$($v.Nome) não existe mais - fica de fora" }
        $frota = @($frota | Where-Object { $existentes.nomeVeiculo -contains $_.Nome })

        $ultima = Api 'Get' '/rota?pagina=1&tamanhoPagina=1'
        if ($ultima.total -eq 0) { throw 'Nenhuma rota encontrada para continuar.' }
        $inicio = if ($Desde) { $Desde.Date } else { ([DateTime]$ultima.itens[0].dataInicio).Date }
        if ($inicio -ge $hoje) { throw 'Já existe rota de hoje: a massa está em dia. Para preencher um intervalo mesmo assim, use -Desde.' }

        $primeira = Api 'Get' "/rota?pagina=$($ultima.total)&tamanhoPagina=1"
        $inicioDosPrecos = ([DateTime]$primeira.itens[0].dataInicio).Date
        $ultimoDia = $hoje
        $diasDeAtraso = 7
        $rng = New-Object Random($Semente + $inicio.Year * 1000 + $inicio.DayOfYear)
    } else {
        if ($existentes.Count -gt 0) {
            throw "A empresa '$($sessao.nomeEmpresa)' já tem $($existentes.Count) veículo(s). Use -Continuar para seguir de onde parou."
        }

        if (-not $SenhaUsuarios) { $SenhaUsuarios = Read-Host 'Senha para os motoristas e o supervisor (mín. 6, com maiúscula e número)' -AsSecureString }
        $script:senhaUsuariosTexto = Texto-Plano $SenhaUsuarios
        if ($script:senhaUsuariosTexto -notmatch '^(?=.*[A-Z])(?=.*\d).{6,}$') { throw 'A senha precisa de 6+ caracteres, uma maiúscula e um número.' }
    }

    if ($Simular) {
        Nota 'SIMULAÇÃO - só leitura, nada será gravado'
    } else {
        Write-Host "`nIsto vai gravar registros em '$($sessao.nomeEmpresa)', de $($inicio.ToString('dd/MM/yyyy')) até hoje." -ForegroundColor Yellow
        if (-not $Confirmar -and (Read-Host "Digite 'sim' para continuar") -ne 'sim') { Write-Host 'Cancelado.'; exit 1 }
    }
}

# ============================================================================
# 2. Catálogos
# ============================================================================

function Mapa-Por-Nome([string] $caminho) {
    $mapa = @{}
    if ($semApi) { return $mapa }
    foreach ($item in @(Api 'Get' $caminho)) { $mapa[$item.nome] = $item.id }
    $mapa
}

function Id-Do-Catalogo($mapa, [string] $nome, [string] $caminho) {
    if (-not $mapa.ContainsKey($nome)) {
        $mapa[$nome] = (Api 'Post' $caminho @{ nome = $nome }).id
    }
    $mapa[$nome]
}

# Tipo com intervalo em meses exige prazo (RN24).
function Corpo-Do-Agendamento($v, [string] $tipo, $km, $prazo) {
    if (-not $prazo -and $mesesDoTipo[$tipo]) { $prazo = (Get-Date).Date.AddMonths($mesesDoTipo[$tipo]) }
    $corpo = @{ veiculoId = $v.Id; tipoManutencaoId = $tiposManutencao[$tipo] }
    if ($null -ne $km) { $corpo.quilometragemPrevista = $km }
    if ($prazo) { $corpo.dataPrevista = DataIso $prazo }
    $corpo
}

Passo 'Catálogos'
$tiposCombustivel = Mapa-Por-Nome '/tipocombustivel'
$tiposDespesa     = Mapa-Por-Nome '/tipodespesa'
$tiposManutencao  = Mapa-Por-Nome '/tipomanutencao'
$mesesDoTipo = @{}
if (-not $semApi) { foreach ($t in @(Api 'Get' '/tipomanutencao')) { $mesesDoTipo[$t.nome] = $t.intervaloMeses } }

foreach ($c in $precoBase.Keys)  { Id-Do-Catalogo $tiposCombustivel $c '/tipocombustivel' | Out-Null }
foreach ($d in @('Pedágio', 'Multa de trânsito', 'Seguro', 'Lavagem', 'Estacionamento', 'IPVA')) {
    Id-Do-Catalogo $tiposDespesa $d '/tipodespesa' | Out-Null
}
foreach ($m in ($preventivas.Tipo + $avulsas.Tipo)) {
    if (-not $tiposManutencao.ContainsKey($m)) {
        $tiposManutencao[$m] = (Api 'Post' '/tipomanutencao' @{ nome = $m }).id
    }
}

$postosExistentes = Mapa-Por-Nome '/posto'
foreach ($p in $postos) {
    $p.Id = $postosExistentes[$p.Nome]
    if (-not $p.Id) { $p.Id = (Api 'Post' '/posto' @{ nome = $p.Nome; cidade = $p.Cidade }).id }
}
Ok "$($postos.Count) postos credenciados"

# ============================================================================
# 3. Usuários
# ============================================================================

function Convidar([string] $email, [string] $role, [string] $nome) {
    if ($Simular) { $script:chamadas += 2; return }
    try {
        $convite = Api 'Post' '/convite' @{ email = $email; role = $role }
    } catch {
        if ($_.Exception.Data['Status'] -eq 422) { Nota "$email já existe - mantido"; return }
        throw
    }
    $token = [System.Web.HttpUtility]::UrlDecode(($convite.linkConvite -split 'token=', 2)[1])
    Enviar 'Post' '/convite/aceitar' @{ token = $token; nome = $nome; senha = $script:senhaUsuariosTexto } $false | Out-Null
    Ok "$nome ($role) - $email"
}

if (-not $Continuar) {
    Passo 'Usuários (o limite de 10 aceites por minuto pode pausar esta etapa)'
    for ($i = 0; $i -lt $nomesMotoristas.Count; $i++) {
        Convidar (Email-Derivado "motorista$($i + 1)") 'Motorista' $nomesMotoristas[$i]
    }
    Convidar (Email-Derivado 'supervisor') 'Supervisor' $nomeSupervisor
}

$motoristas = @()
if ($semApi) {
    for ($i = 0; $i -lt $nomesMotoristas.Count; $i++) {
        $motoristas += @{ Id = $i + 1; Nome = $nomesMotoristas[$i]; Livre = $inicio }
    }
} else {
    $emails = if ($Continuar) { @() } else { 1..$nomesMotoristas.Count | ForEach-Object { Email-Derivado "motorista$_" } }
    foreach ($m in @(Api 'Get' '/motorista')) {
        if ($emails -contains $m.email.ToLowerInvariant() -or ($Continuar -and $m.ativo -and $nomesMotoristas -contains $m.nome)) {
            $motoristas += @{ Id = $m.id; Nome = $m.nome; Livre = $inicio }
        }
    }
    if ($motoristas.Count -eq 0) { throw 'Nenhum motorista da massa de demonstração foi encontrado.' }
}

# ============================================================================
# 4. Frota
# ============================================================================

Passo 'Frota'
function Retomar-Veiculo($v, $pendentes, $despesas, $rotas) {
    $atual = $existentes | Where-Object { $_.nomeVeiculo -eq $v.Nome } | Select-Object -First 1
    $v.Id = $atual.id
    $v.Placa = $atual.placa
    $v.Km = [int]$atual.quilometragem
    $v.Livre = $inicio
    $v.Seguros = @($despesas | Where-Object { $_.veiculoId -eq $v.Id -and $_.tipoDespesaNome -eq 'Seguro' } |
                   ForEach-Object { ([DateTime]$_.dataDespesa).ToString('yyyy-MM') })

    $abastecido = (Api 'Get' "/abastecimento?veiculoId=$($v.Id)&pagina=1&tamanhoPagina=1").itens | Select-Object -First 1
    $rodados = if ($abastecido) { $v.Km - $abastecido.odometro } else { 0 }
    $v.Litros = [Math]::Max(0.1 * $v.Tanque, $v.Tanque - $rodados / $v.Kml)

    $lavagem = $despesas | Where-Object { $_.veiculoId -eq $v.Id -and $_.tipoDespesaNome -eq 'Lavagem' } | Select-Object -First 1
    $v.UltimaLavagem = if ($lavagem) { ([DateTime]$lavagem.dataDespesa).Date } else { $inicio.AddDays(-28) }

    $v.Pendentes = @()
    foreach ($p in @($pendentes | Where-Object { $_.veiculoId -eq $v.Id })) {
        $prev = $preventivas + $avulsas | Where-Object { $_.Tipo -eq $p.tipoManutencaoNome } | Select-Object -First 1
        if (-not $prev) { continue }
        $v.Pendentes += @{
            Id = $p.id; Prev = $prev; Intervalo = [int]($prev.Intervalo * $fatorIntervalo[$v.Classe])
            Prevista = $(if ($null -eq $p.quilometragemPrevista) { [int]::MaxValue } else { $p.quilometragemPrevista }); Prazo = $p.dataPrevista; Folga = (SortearInt 0 400)
        }
    }

    foreach ($rota in @($rotas | Where-Object { $_.codigoVeiculo -eq $v.Id -and $_.dataFim })) {
        $livre = ([DateTime]$rota.dataFim).Date.AddDays(1)
        if ($livre -gt $v.Livre) { $v.Livre = $livre }
    }
}

if ($Continuar) {
    $corte = $inicio.AddDays(-5)
    $rotas = @(Ler-Paginas '/rota?' { param($r) [DateTime]$r.dataInicio -lt $corte })
    $rotasAbertas = @(Ler-Paginas '/rota?ativo=true')
    $pendentes = @(Ler-Paginas '/manutencao?status=Pendente')
    $despesas = @(Ler-Paginas "/despesa?de=$($inicio.AddDays(-60).ToString('yyyy-MM-dd'))")
    foreach ($m in $motoristas) {
        foreach ($rota in @($rotas | Where-Object { $_.codigoMotorista -eq $m.Id -and $_.dataFim })) {
            $livre = ([DateTime]$rota.dataFim).Date.AddDays(1)
            if ($livre -gt $m.Livre) { $m.Livre = $livre }
        }
    }
    foreach ($v in $frota) {
        Retomar-Veiculo $v $pendentes $despesas $rotas
        Ok "$($v.Placa)  $($v.Marca) $($v.Nome)  $($v.Km) km"
    }
}

$categorias = @{}
if (-not $Continuar) { foreach ($c in @(Api 'Get' '/categoriaveiculo' | Where-Object { $_ -and -not $semApi })) { $categorias[$c.nome] = $c.id } }

foreach ($v in @($frota | Where-Object { -not $Continuar })) {
    $v.Placa = Nova-Placa
    $v.Km = $v.KmIni + (SortearInt -3000 3000)
    $v.Id = (Api 'Post' '/veiculo' @{
        nomeVeiculo = $v.Nome; marcaVeiculo = $v.Marca; placa = $v.Placa; quilometragem = $v.Km; capacidadeTanque = $v.Tanque
        categoriaVeiculoId = $categorias[$categoriaDaClasse[$v.Classe]]
    }).id
    $v.Livre = $inicio
    $v.Litros = $v.Tanque * (Sortear 0.4 0.9)
    $v.UltimaLavagem = $inicio.AddDays((SortearInt 0 25))
    $v.Pendentes = @()

    foreach ($prev in $preventivas) {
        $intervalo = [int]($prev.Intervalo * $fatorIntervalo[$v.Classe])
        $prevista = [int]([Math]::Round(($v.Km + $intervalo * (Sortear 0.08 1.0)) / 100) * 100)
        $id = (Api 'Post' '/manutencao' (Corpo-Do-Agendamento $v $prev.Tipo $prevista $null)).id
        $v.Pendentes += @{ Id = $id; Prev = $prev; Intervalo = $intervalo; Prevista = $prevista; Folga = (SortearInt 0 400) }
    }
    Ok "$($v.Placa)  $($v.Marca) $($v.Nome)  $($v.Km) km"
}

# ============================================================================
# 5. Operação dia a dia
# ============================================================================

$contagem = [ordered]@{ Rotas = 0; Abastecimentos = 0; Manutencoes = 0; Despesas = 0 }

function Preco-Do-Litro([string] $comb, $posto, [DateTime] $dia) {
    $tendencia = ($dia - $inicioDosPrecos).TotalDays * 0.0018
    [decimal][Math]::Round($precoBase[$comb] + $posto.Ajuste + $tendencia + (Sortear -0.04 0.04), 2)
}

function Lancar-Despesa($v, [string] $tipo, [double] $valor, [DateTime] $data, $motoristaId, [string] $obs) {
    $corpo = @{ veiculoId = $v.Id; tipoDespesaId = $tiposDespesa[$tipo]; valor = (Dinheiro $valor); dataDespesa = (DataIso $data) }
    if ($motoristaId) { $corpo.motoristaId = $motoristaId }
    if ($obs) { $corpo.observacao = $obs }
    Api 'Post' '/despesa' $corpo | Out-Null
    $contagem.Despesas++
}

function Abrir-Rota($v, $m, [DateTime] $saida, $destino) {
    $rota = Api 'Post' '/rota' @{
        enderecoPartida = $deposito.Endereco; enderecoChegada = $destino.Endereco
        latitudePartida = $deposito.Lat;      longitudePartida = $deposito.Lon
        latitudeChegada = $destino.Lat;       longitudeChegada = $destino.Lon
        codigoMotorista = $m.Id; codigoVeiculo = $v.Id
        dataInicio = (DataIso $saida); kmInicial = $v.Km
    }
    $contagem.Rotas++
    $rota.id
}

# Consome o percurso e reabastece quando o tanque chega à reserva, gravando o odômetro
# do ponto do reabastecimento: é isso que deixa o km/l tanque a tanque coerente.
function Rodar($v, $m, [int] $km, [DateTime] $saida, [double] $horas) {
    $kml = $v.Kml * (Sortear 0.93 1.07)
    $percorrido = 0
    while ($true) {
        $restante = $km - $percorrido
        if ($v.Litros - $restante / $kml -ge 0.22 * $v.Tanque) {
            $v.Litros -= $restante / $kml
            break
        }
        $ate = [Math]::Max(5, [int](($v.Litros - (Sortear 0.12 0.22) * $v.Tanque) * $kml))
        $ate = [Math]::Min($ate, $restante - 1)
        $percorrido += $ate
        $v.Litros -= $ate / $kml

        $postosPossiveis = @($postos | Where-Object { $_.Urbano -or $v.Classe -in 'medio', 'pesado' })
        $posto = Escolher $postosPossiveis
        $litros = [decimal][Math]::Round($v.Tanque - $v.Litros, 2)
        $quando = $saida.AddHours($horas * $percorrido / $km)
        $corpo = @{
            veiculoId = $v.Id; motoristaId = $m.Id
            tipoCombustivelId = $tiposCombustivel[$v.Comb]; postoId = $posto.Id
            litros = $litros; valorLitro = (Preco-Do-Litro $v.Comb $posto $quando)
            odometro = $v.Km + $percorrido
            notaFiscal = "NFC-e $(SortearInt 100000 999999)"
            dataAbastecimento = (DataIso $quando)
        }
        if (Chance 0.6) { $corpo.frentista = Escolher $frentistas }
        Api 'Post' '/abastecimento' $corpo | Out-Null
        $contagem.Abastecimentos++
        $v.Litros = $v.Tanque
    }
}

function Concluir-Preventivas($v, [DateTime] $quando, [bool] $deixarAtrasar) {
    foreach ($p in @($v.Pendentes)) {
        $venceu = $v.Km -ge $p.Prevista - $p.Folga -or ($p.Prazo -and [DateTime]$p.Prazo -le $quando)
        if (-not $venceu -or $deixarAtrasar) { continue }
        $custo = (Sortear $p.Prev.Custo[0] $p.Prev.Custo[1]) * $v.Mult
        Api 'Post' "/manutencao/$($p.Id)/concluir" @{
            quilometragemRealizada = $v.Km; dataRealizacao = (DataIso $quando); custo = (Dinheiro $custo)
        } | Out-Null
        $contagem.Manutencoes++

        if ($p.Intervalo -eq 0) {
            $v.Pendentes = @($v.Pendentes | Where-Object { $_.Id -ne $p.Id })
            continue
        }

        $p.Prevista = [int]([Math]::Round(($v.Km + $p.Intervalo) / 100) * 100)
        $p.Folga = SortearInt 0 400
        $p.Id = (Api 'Post' '/manutencao' (Corpo-Do-Agendamento $v $p.Prev.Tipo $p.Prevista $null)).id
    }
}

$limiteFim = (Get-Date).AddHours(-1)

function Encerrar-Rota-Esquecida($rota) {
    $v = $frota | Where-Object { $_.Id -eq $rota.codigoVeiculo }
    $m = $motoristas | Where-Object { $_.Id -eq $rota.codigoMotorista }
    $saida = [DateTime]$rota.dataInicio
    if ($saida.Date -ge $hoje) {
        if ($v) { $v.Livre = [DateTime]::MaxValue }
        if ($m) { $m.Livre = [DateTime]::MaxValue }
        return
    }
    if (-not $v -or -not $m) { return }

    $destino = $locaisRegionais | Where-Object { $_.Endereco -eq $rota.enderecoChegada }
    $km = if ($destino) { [int]((Distancia-Km $deposito $destino) * 1.28 * 2 + (SortearInt 8 40)) } else { SortearInt 80 170 }
    $horas = $km / $velocidade[$v.Classe] + 1
    if ($horas -gt 11) { $horas += 10 }
    $chegada = $saida.AddHours($horas)
    if ($chegada -gt $limiteFim) { $chegada = $limiteFim; $horas = ($chegada - $saida).TotalHours }

    Rodar $v $m $km $saida $horas
    $v.Km += $km
    Api 'Post' "/rota/$($rota.id)/encerrar" @{ kmFinal = $v.Km; dataFim = (DataIso $chegada) } | Out-Null
    $livre = $chegada.Date.AddDays(1)
    foreach ($quem in $v, $m) { if ($livre -gt $quem.Livre) { $quem.Livre = $livre } }
    Ok "rota de $($m.Nome) com $($v.Placa), aberta em $($saida.ToString('dd/MM')), encerrada com $km km"
}

if ($Continuar) {
    Passo 'Rotas que ficaram abertas'
    foreach ($rota in $rotasAbertas) { Encerrar-Rota-Esquecida $rota }
}

Passo "Operação de $($inicio.ToString('dd/MM/yyyy')) a $($ultimoDia.ToString('dd/MM/yyyy'))"
$diasSimulados = ($hoje - $inicio).Days
$multasNoPeriodo = if ($Continuar) { @(Embaralhar $multas | Select-Object -First ([int][Math]::Floor($diasSimulados / 30 + 0.5))) } else { $multas }
$margem = [Math]::Min(5, [int][Math]::Floor($diasSimulados / 3))
$multasPendentes = @($multasNoPeriodo | ForEach-Object { $inicio.AddDays((SortearInt $margem ($diasSimulados - $margem))) } | Sort-Object)
$mesAtual = -1

for ($dia = $inicio; $dia -le $ultimoDia; $dia = $dia.AddDays(1)) {
    if ($dia.Month -ne $mesAtual) {
        $mesAtual = $dia.Month
        Nota ("{0:MM/yyyy}  ({1} chamadas até aqui)" -f $dia, $script:chamadas)

        # Parcela do seguro no dia 10; o IPVA dos dois pesados cai no segundo mês.
        foreach ($v in $frota) {
            $vencimento = (Get-Date -Year $dia.Year -Month $dia.Month -Day 10).Date
            if ($vencimento -lt $inicio -or $vencimento -ge $hoje) { continue }
            if ($v.Seguros -contains $vencimento.ToString('yyyy-MM')) { continue }
            Lancar-Despesa $v 'Seguro' ((Sortear 170 230) * $v.Mult) $vencimento $null "Parcela mensal do seguro - $($vencimento.ToString('MM/yyyy'))"
            if (-not $Continuar -and $v.Classe -eq 'pesado' -and $dia.Month -eq $inicio.AddMonths(1).Month) {
                Lancar-Despesa $v 'IPVA' ($v.Mult * 980) $vencimento $null "IPVA $($dia.Year) - parcela única"
            }
        }
    }

    if ($dia.DayOfWeek -eq 'Sunday') { continue }
    $probabilidade = if ($dia.DayOfWeek -eq 'Saturday') { 0.25 } else { 0.72 }
    $fimDaJanela = $dia -ge $hoje.AddDays(-$diasDeAtraso)

    foreach ($v in (Embaralhar $frota)) {
        if ($v.Livre -gt $dia -or -not (Chance $probabilidade)) { continue }
        $livres = @($motoristas | Where-Object { $_.Livre -le $dia })
        if ($livres.Count -eq 0) { break }
        $m = Escolher $livres

        if ($v.Classe -in 'leve', 'van') {
            $destino = Escolher $locaisUrbanos
            $km = if ($v.Classe -eq 'leve') { SortearInt 45 170 } else { SortearInt 80 250 }
        } else {
            $opcoes = @($locaisRegionais | Where-Object { $v.Classe -eq 'pesado' -or (Distancia-Km $deposito $_) -le 260 })
            $destino = Escolher $opcoes
            $km = [int]((Distancia-Km $deposito $destino) * 1.28 * 2 + (SortearInt 8 40))
        }

        $saida = $dia.AddMinutes((SortearInt 360 520))
        $horas = $km / $velocidade[$v.Classe] + (Sortear 0.5 2.0)
        if ($horas -gt 11) { $horas += 10 }
        $chegada = $saida.AddHours($horas)
        if ($chegada -gt $limiteFim) { continue }

        # Km sem rota (RN31): o veículo rodou sem ninguém registrar.
        if (Chance 0.015) { $v.Km += SortearInt 18 95 }
        $rotaId = Abrir-Rota $v $m $saida $destino
        Rodar $v $m $km $saida $horas
        $v.Km += $km
        Api 'Post' "/rota/$rotaId/encerrar" @{ kmFinal = $v.Km; dataFim = (DataIso $chegada) } | Out-Null

        $v.Livre = $chegada.Date.AddDays(1)
        $m.Livre = $chegada.Date.AddDays(1)

        if ($destino.Pracas -gt 0 -and (Chance 0.85)) {
            $valor = $destino.Pracas * 2 * 4.10 * $v.Eixos
            Lancar-Despesa $v 'Pedágio' $valor $chegada $m.Id "Ida e volta - $($destino.Endereco.Split(',')[-1].Trim())"
        }
        if ($v.Classe -in 'leve', 'van' -and (Chance 0.06)) {
            Lancar-Despesa $v 'Estacionamento' (Sortear 12 35) $saida.AddHours(2) $m.Id $null
        }
        if ($multasPendentes.Count -gt 0 -and $dia -ge $multasPendentes[0]) {
            $multa = @($multasNoPeriodo)[@($multasNoPeriodo).Count - $multasPendentes.Count]
            Lancar-Despesa $v 'Multa de trânsito' $multa.Valor $saida.AddHours(1) $m.Id $multa.Obs
            $multasPendentes = @($multasPendentes | Select-Object -Skip 1)
        }

        $atrasa = $fimDaJanela -and ($veiculosQueAtrasam -contains $v.Nome)
        Concluir-Preventivas $v $chegada.AddHours(1) $atrasa
    }

    foreach ($v in $frota) {
        if (($dia - $v.UltimaLavagem).Days -ge 28 -and $dia.DayOfWeek -eq 'Saturday') {
            Lancar-Despesa $v 'Lavagem' ((Sortear 55 80) * [Math]::Sqrt($v.Mult)) $dia.AddHours(10) $null $null
            $v.UltimaLavagem = $dia
        }
    }
}

# ============================================================================
# 6. Retrato de hoje: alertas no dashboard e duas rotas em andamento
# ============================================================================

Passo 'Situação atual'

# Na continuação os tipos e veículos mudam, para não repetir o que acabou de ser feito.
$retrato = if ($Continuar) {
    @{ Atrasada = 'Rodízio de pneus'; Bateria = 'Fiorino Furgão'
       Vencendo = @(@('Daily 35-160', 'Troca de filtro de ar'), @('Strada Freedom', 'Troca de filtro de ar'), @('Accelo 1017', 'Troca de pneus')) }
} else {
    @{ Atrasada = 'Troca de filtro de ar'; Bateria = 'Strada Freedom'
       Vencendo = @(@('Fiorino Furgão', 'Troca de filtro de ar'), @('Master Furgão', 'Troca de filtro de ar'), @('Atego 2430', 'Troca de pneus')) }
}

function Agendar([string] $veiculo, [string] $tipo, $kmAdiante, [string] $obs, $prazo) {
    $v = $frota | Where-Object { $_.Nome -eq $veiculo }
    if (-not $v -or ($v.Pendentes | Where-Object { $_.Prev.Tipo -eq $tipo })) { return }
    $corpo = Corpo-Do-Agendamento $v $tipo $(if ($null -ne $kmAdiante) { $v.Km + $kmAdiante }) $prazo
    if ($obs) { $corpo.observacao = $obs }
    Api 'Post' '/manutencao' $corpo | Out-Null
}

# Atrasadas: os veículos de $veiculosQueAtrasam passaram da prevista sem concluir.
# Se a sorte não os levou até lá, força uma preventiva já vencida.
foreach ($nome in $veiculosQueAtrasam) {
    $v = $frota | Where-Object { $_.Nome -eq $nome }
    if (-not ($v.Pendentes | Where-Object { $_.Prevista -le $v.Km })) {
        Agendar $nome $retrato.Atrasada (-(SortearInt 300 900)) 'Ficou para a próxima parada'
    }
}

# Vencendo: dentro da faixa de aviso de 500 km.
foreach ($par in $retrato.Vencendo) { Agendar $par[0] $par[1] (SortearInt 150 450) }
Agendar $retrato.Bateria 'Troca de bateria' $null 'Bateria falhando na partida a frio' $hoje.AddDays(12)
Ok 'manutenções atrasadas e vencendo para o dashboard'

$emRota = @(
    @{ Veiculo = 'Sprinter 417'; Destino = $locaisUrbanos[1] }
    @{ Veiculo = 'Atego 2430';   Destino = $locaisRegionais[2] }
)
$saidaHoje = (Get-Date).AddMinutes(-40)
$disponiveis = @($motoristas | Where-Object { $_.Livre -ne [DateTime]::MaxValue })
for ($i = 0; $i -lt [Math]::Min($emRota.Count, $disponiveis.Count); $i++) {
    $v = $frota | Where-Object { $_.Nome -eq $emRota[$i].Veiculo -and $_.Livre -ne [DateTime]::MaxValue }
    if (-not $v) { continue }
    $m = $disponiveis[$i]
    Abrir-Rota $v $m $saidaHoje $emRota[$i].Destino | Out-Null
    Ok "$($m.Nome) em rota com $($v.Placa) ($($v.Nome))"
}

# ============================================================================
# Resumo
# ============================================================================

Passo 'Pronto'
foreach ($k in $contagem.Keys) { Write-Host ('    {0,-16} {1}' -f $k, $contagem[$k]) }
Write-Host ('    {0,-16} {1}' -f 'Chamadas à API', $script:chamadas)

if (-not $Simular -and -not $Continuar) {
    Write-Host "`nLogins criados (senha informada no início):" -ForegroundColor Green
    for ($i = 0; $i -lt $nomesMotoristas.Count; $i++) {
        Write-Host ('    {0,-40} Motorista  {1}' -f (Email-Derivado "motorista$($i + 1)"), $nomesMotoristas[$i])
    }
    Write-Host ('    {0,-40} Supervisor {1}' -f (Email-Derivado 'supervisor'), $nomeSupervisor)
}

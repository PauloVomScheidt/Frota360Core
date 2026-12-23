#!/usr/bin/env bash
# Dump do Postgres de produção para o S3. Roda NA EC2 pelo frota360-backup.timer.
set -euo pipefail

: "${BACKUP_BUCKET:?}" "${AWS_REGION:?}"
arquivo_env="${ARQUIVO_ENV:-/opt/frota360/.env}"
imds=http://169.254.169.254/latest

umask 077
pasta=$(mktemp -d /var/tmp/frota360-backup.XXXXXX)
trap 'rm -rf "$pasta"' EXIT
dump="$pasta/banco.dump"

docker exec frota360-db sh -c 'pg_dump -Fc -U "$POSTGRES_USER" -d "$POSTGRES_DB"' > "$dump"
docker exec -i frota360-db pg_restore --list < "$dump" | grep 'TABLE DATA' > /dev/null \
  || { echo "O dump gerado não contém dados." >&2; exit 1; }

token=$(curl -sSf -m 10 -X PUT "$imds/api/token" -H 'X-aws-ec2-metadata-token-ttl-seconds: 300')
imds_get() { curl -sSf -m 10 -H "X-aws-ec2-metadata-token: $token" "$imds/meta-data/iam/security-credentials/$1"; }
credenciais=$(imds_get "$(imds_get '')")

chave="postgres/frota360-$(date +%Y-%m-%dT%H%M%S).dump"
hash=$(sha256sum "$dump" | cut -d' ' -f1)

# As credenciais vão pelo stdin (-K -) para não aparecerem na lista de processos.
jq -r '"user = \"\(.AccessKeyId):\(.SecretAccessKey)\"\nheader = \"x-amz-security-token: \(.Token)\""' <<< "$credenciais" |
  curl -sS --fail-with-body --retry 3 -m 600 -K - --aws-sigv4 "aws:amz:$AWS_REGION:s3" \
    -H "x-amz-content-sha256: $hash" -T "$dump" \
    "https://$BACKUP_BUCKET.s3.$AWS_REGION.amazonaws.com/$chave"

tamanho=$(stat -c %s "$dump")
echo "Backup enviado: s3://$BACKUP_BUCKET/$chave ($tamanho bytes)"

ler_env() { sed -n "s/^$1=//p" "$arquivo_env" | tail -1 | tr -d '\r'; }
endpoint=$(ler_env OTEL_EXPORTER_OTLP_ENDPOINT)
cabecalho=$(ler_env OTEL_EXPORTER_OTLP_HEADERS)
[[ -n "$endpoint" ]] || { echo "Sem endpoint OTLP: o alerta de backup atrasado não vai funcionar." >&2; exit 0; }

agora=$(date +%s)
jq -n --arg nanos "${agora}000000000" --argjson agora "$agora" --argjson tamanho "$tamanho" '
  def medida($nome; $valor): {name: $nome, gauge: {dataPoints: [{timeUnixNano: $nanos, asDouble: $valor}]}};
  {resourceMetrics: [{
    resource: {attributes: [{key: "service.name", value: {stringValue: "frota360-backup"}}]},
    scopeMetrics: [{metrics: [
      medida("frota360_backup_ultimo_sucesso"; $agora),
      medida("frota360_backup_tamanho"; $tamanho)]}]}]}' > "$pasta/metrica.json"

printf 'header = "%s"\n' "$(sed 's/=/: /; s/%20/ /g' <<< "$cabecalho")" |
  curl -sS --fail-with-body --retry 3 -m 30 -K - -H 'Content-Type: application/json' \
    --data-binary "@$pasta/metrica.json" "${endpoint%/}/v1/metrics" > /dev/null \
  || echo "O backup foi enviado, mas a métrica do Grafana falhou." >&2

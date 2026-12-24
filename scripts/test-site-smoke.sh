#!/usr/bin/env bash
# Testa o smoke test do deploy-site.yml: tira o `run:` do passo `smoke-http` do próprio workflow e o roda contra
# um servidor local que responde os cabeçalhos de cada caso. O site completo passa; cada cabeçalho ausente e o
# health path quebrado falham.
# Uso: scripts/test-site-smoke.sh   (precisa de bash, awk, curl e python3 no PATH)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SERVER=''; OUT="$(mktemp -d)"; trap '[ -z "$SERVER" ] || { kill "$SERVER"; wait "$SERVER"; } 2>/dev/null || true; rm -rf "$OUT"' EXIT

awk '/^ *id: smoke-http$/ { s = 1; next }
     s && /^      - / { exit }
     s && r { sub(/^          /, ""); print }
     s && /^ *run: \|$/ { r = 1 }' "$ROOT/.github/workflows/deploy-site.yml" > "$OUT/smoke.sh"
# Sem isto, um passo renomeado ou movido deixaria o teste verde sem ter rodado nada.
grep -qi 'content-security-policy' "$OUT/smoke.sh" \
  || { echo "FAIL: não achei o run: do passo smoke-http em deploy-site.yml"; exit 1; }

# O primeiro segmento do caminho escolhe o caso: /<caso>/ é a página, /<caso>/health é o health path.
python3 - "$OUT/port" <<'PY' &
import sys
from http.server import BaseHTTPRequestHandler, HTTPServer

CSP = ("Content-Security-Policy", "default-src 'self'; script-src 'nonce-dGVzdGU='")
HSTS = ("Strict-Transport-Security", "max-age=31536000; includeSubDomains")
NOSNIFF = ("X-Content-Type-Options", "nosniff")
CASES = {
    "ok": [CSP, HSTS, NOSNIFF],
    "sem-csp": [HSTS, NOSNIFF],
    "csp-sem-nonce": [("Content-Security-Policy", "default-src 'self'"), HSTS, NOSNIFF],
    "sem-hsts": [CSP, NOSNIFF],
    "sem-nosniff": [CSP, HSTS],
    "health-404": [CSP, HSTS, NOSNIFF],
}


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        case, _, rest = self.path.lstrip("/").partition("/")
        found = case in CASES and rest in ("", "health") and not (case == "health-404" and rest == "health")
        self.send_response(200 if found else 404)
        for name, value in CASES.get(case, []) if found else []:
            self.send_header(name, value)
        self.send_header("Content-Length", "0")
        self.end_headers()

    def log_message(self, *args):
        pass


server = HTTPServer(("127.0.0.1", 0), Handler)
with open(sys.argv[1], "w") as f:
    f.write(str(server.server_port))
server.serve_forever()
PY
SERVER=$!
for _ in $(seq 50); do [ -s "$OUT/port" ] && break; sleep 0.1; done
[ -s "$OUT/port" ] || { echo "FAIL: o servidor de teste não subiu"; exit 1; }
BASE="http://127.0.0.1:$(cat "$OUT/port")"

rc=0
# caso <nome> <passa|falha> [erro esperado]. O runner roda o passo com `bash -e`, por isso o -e aqui.
# Em todo caso a página responde 200: a falha tem de vir do cabeçalho (ou do health path), não do servidor.
caso() {
  local name="$1" want="$2" msg="${3:-}" out code=0
  out="$(URL="$BASE/$name" HEALTH=/health SMOKE_HEADER='' RUNNER_TEMP="$OUT" bash -e "$OUT/smoke.sh" 2>&1)" || code=$?
  if [ "$want" = passa ]; then
    [ "$code" = 0 ] && ! grep -q '::error::' <<< "$out" && { echo "ok   $name: passa"; return; }
  elif [ "$code" != 0 ] && grep -qF "/$name/ -> 200" <<< "$out" && { [ -z "$msg" ] || { [ "$(grep -c '::error::' <<< "$out")" = 1 ] && grep -qF "$msg" <<< "$out"; }; }; then
    echo "ok   $name: falha${msg:+ com \"$msg\"}"; return
  fi
  echo "FAIL $name (exit $code, esperado: $want${msg:+ com \"$msg\"}):"; echo "$out"; rc=1
}
caso ok passa
# Sem CSP o passo falha, mas sem o ::error::: o grep sem resultado, com pipefail e o -e do runner, encerra o
# passo antes do err(). Por isso este caso só afirma a falha, não a mensagem.
caso sem-csp falha
caso csp-sem-nonce falha 'não usa nonce nem hashes'
caso sem-hsts falha 'sem Strict-Transport-Security'
caso sem-nosniff falha 'sem X-Content-Type-Options: nosniff'
caso health-404 falha '/health respondeu 404'
exit $rc

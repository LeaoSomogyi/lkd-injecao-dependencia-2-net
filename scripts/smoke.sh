#!/usr/bin/env bash
# Smoke test do contrato HTTP — IDÊNTICO nos repos -java e -net.
# Uso: BASE_URL=http://localhost:8081 ./scripts/smoke.sh
set -euo pipefail
BASE_URL="${BASE_URL:-http://localhost:8080}"
API_KEY="${API_KEY:-lkd-demo-key}"
fail() { echo "❌ $1"; exit 1; }
ok()   { echo "✅ $1"; }

echo "Aguardando $BASE_URL/health ..."
for i in $(seq 1 60); do
  if curl -fsS "$BASE_URL/health" >/dev/null 2>&1; then break; fi
  sleep 2
  [ "$i" = 60 ] && fail "app não respondeu /health em 120s"
done
ok "/health"

hdr=$(mktemp); body=$(mktemp); body2=$(mktemp)

# --- Peça 1 e 2: lifetimes + RequestContext ---------------------------------
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -H 'X-Correlation-Id: smoke-123' "$BASE_URL/api/di/lifetimes")
[ "$code" = 200 ] || fail "lifetimes devolveu $code"
grep -qi '^x-correlation-id: smoke-123' "$hdr" || fail "correlation id recebido não voltou no header"
jq -e '.requestId == "smoke-123"' "$body" >/dev/null || fail "RequestContext não recebeu o correlation id: $(cat "$body")"
jq -e '.singleton.same and .scoped.same and (.transient.same | not) and (.transientFromProvider.same | not)' "$body" >/dev/null \
  || fail "lifetimes inesperados: $(cat "$body")"
jq -e '.created.singleton == 1' "$body" >/dev/null || fail "singleton criado mais de uma vez: $(cat "$body")"
ok "lifetimes: $(jq -c '{singleton,scoped,transient}' "$body")"

code=$(curl -s -o "$body2" -w '%{http_code}' "$BASE_URL/api/di/lifetimes")
[ "$code" = 200 ] || fail "lifetimes (2ª chamada) devolveu $code"
[ "$(jq -r .singleton.controller "$body")" = "$(jq -r .singleton.controller "$body2")" ] || fail "singleton mudou entre requisições"
[ "$(jq -r .scoped.controller "$body")" != "$(jq -r .scoped.controller "$body2")" ] || fail "scoped NÃO mudou entre requisições"
jq -e '.requestId | length > 0' "$body2" >/dev/null || fail "correlation id não foi gerado"
ok "singleton estável, scoped por requisição; transient no controller: $(jq -r .transient.controller "$body") -> $(jq -r .transient.controller "$body2")"

# --- CRUD + API key + validação ------------------------------------------------
payload='{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H 'Content-Type: application/json' -d "$payload" "$BASE_URL/api/products")
[ "$code" = 401 ] || fail "POST sem api key devolveu $code (esperado 401)"
jq -e '.status == 401 and (.correlationId | length > 0)' "$body" >/dev/null || fail "401 não é ProblemDetails com correlationId: $(cat "$body")"
grep -qi '^x-correlation-id:' "$hdr" || fail "401 sem header X-Correlation-Id"
ok "POST sem api key -> 401 ProblemDetails"

code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H 'Content-Type: application/json' -H "X-Api-Key: $API_KEY" -d '{"name":"","sku":"","price":0,"stock":-1}' "$BASE_URL/api/products")
[ "$code" = 400 ] || fail "POST inválido devolveu $code (esperado 400)"
jq -e '.errors.name and .errors.price and .errors.stock' "$body" >/dev/null || fail "400 sem errors camelCase: $(cat "$body")"
ok "POST inválido -> 400 com errors"

code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H 'Content-Type: application/json' -H "X-Api-Key: $API_KEY" -d "$payload" "$BASE_URL/api/products")
[ "$code" = 201 ] || fail "POST válido devolveu $code: $(cat "$body")"
grep -qi '^location:' "$hdr" || fail "201 sem header Location"
id=$(jq -r .id "$body")
ok "POST -> 201 (id $id)"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id")
[ "$code" = 200 ] || fail "GET por id devolveu $code"
jq -e '.name == "Teclado" and .stock == 10 and (.createdAt | endswith("Z"))' "$body" >/dev/null || fail "GET com formato inesperado: $(cat "$body")"
ok "GET por id -> 200"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/000000000000000000000000")
[ "$code" = 404 ] || fail "GET inexistente devolveu $code"
jq -e '.status == 404 and (.correlationId | length > 0)' "$body" >/dev/null || fail "404 não é ProblemDetails: $(cat "$body")"
ok "GET inexistente -> 404"

# --- Peça 3: várias implementações (políticas de preço) -----------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id/price?policy=black-friday")
[ "$code" = 200 ] || fail "price black-friday devolveu $code"
jq -e '.policy == "black-friday" and .discountPercent == 30 and .finalPrice == 139.93 and .basePrice == 199.9' "$body" >/dev/null || fail "price inesperado: $(cat "$body")"
ok "price black-friday -> $(jq -c . "$body")"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id/price")
[ "$code" = 200 ] || fail "price sem policy devolveu $code"
jq -e '.policy == "regular" and .finalPrice == 199.9' "$body" >/dev/null || fail "policy padrão não é regular: $(cat "$body")"
ok "price sem policy -> regular"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id/price?policy=natal")
[ "$code" = 400 ] || fail "policy desconhecida devolveu $code (esperado 400)"
jq -e '.title == "Unknown pricing policy" and (.detail | endswith("Available: black-friday, clearance, regular."))' "$body" >/dev/null || fail "400 de policy inesperado: $(cat "$body")"
ok "policy desconhecida -> 400"

# --- Peça 4: decorator ------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/di/decorator")
[ "$code" = 200 ] || fail "decorator devolveu $code"
jq -e '.chain == ["CountingProductRepository","MongoProductRepository"] and .calls.insert >= 1 and .calls.findById >= 2' "$body" >/dev/null || fail "decorator inesperado: $(cat "$body")"
ok "decorator -> $(jq -c . "$body")"

# --- Peça 5: registros do container ---------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/di/registrations")
[ "$code" = 200 ] || fail "registrations devolveu $code"
jq -e '[.services[].lifetime] | (index("singleton") != null) and (index("scoped") != null) and (index("transient") != null)' "$body" >/dev/null || fail "registrations sem os 3 lifetimes: $(cat "$body")"
jq -e '[.services[] | select(.name == "black-friday")] | length == 1' "$body" >/dev/null || fail "registrations sem a política black-friday: $(cat "$body")"
jq -e '[.services[] | select(.implementation == "CountingProductRepository")] | length == 1' "$body" >/dev/null || fail "registrations sem o decorator: $(cat "$body")"
ok "registrations: $(jq '.services | length' "$body") registros"

code=$(curl -s -o /dev/null -w '%{http_code}' -X DELETE -H "X-Api-Key: $API_KEY" "$BASE_URL/api/products/$id")
[ "$code" = 204 ] || fail "DELETE devolveu $code"
ok "DELETE -> 204"

# --- Swagger ----------------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/openapi/v1.json")
[ "$code" = 200 ] || fail "openapi devolveu $code"
jq -e '.paths["/api/products"] and .components.securitySchemes.ApiKey' "$body" >/dev/null || fail "openapi sem /api/products ou sem esquema ApiKey"
ok "openapi"

code=$(curl -s -L -o /dev/null -w '%{http_code}' "$BASE_URL/swagger")
[ "$code" = 200 ] || fail "swagger ui devolveu $code"
ok "swagger ui"

echo "🎉 smoke test OK em $BASE_URL"

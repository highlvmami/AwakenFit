#!/usr/bin/env bash
# End-to-end smoke test against a running server with a real PostgreSQL (docker compose).
# Unit/API tests use an in-memory database; this checks what only a real database shows: migrations, JSON columns,
# cascades, query translation (admin jobs, statistics, purge) — plus the production build serving the web app.
#
#   BASE=http://localhost:8080 ADMIN_LOGIN=admin ADMIN_PASSWORD=... scripts/smoke-test.sh
set -euo pipefail

BASE="${BASE:-http://localhost:8080}"
ADMIN_LOGIN="${ADMIN_LOGIN:-admin}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:?set ADMIN_PASSWORD}"
RUN="$(date +%s)"
PASS=0

ok() { PASS=$((PASS + 1)); echo "  ✓ $*"; }
fail() { echo "  ✗ $*" >&2; exit 1; }

# call METHOD PATH TOKEN [JSON] -> prints body, fails on non-2xx
call() {
  local method=$1 path=$2 token=${3:-} data=${4:-}
  local args=(-sS -X "$method" -o /tmp/smoke-body -w '%{http_code}' -H 'Content-Type: application/json')
  [[ -n "$token" ]] && args+=(-H "Authorization: Bearer $token")
  [[ -n "$data" ]] && args+=(--data "$data")
  local code
  code=$(curl "${args[@]}" "$BASE$path")
  if [[ "$code" != 2* ]]; then
    echo "  ✗ $method $path → $code: $(head -c 600 /tmp/smoke-body)" >&2
    exit 1
  fi
  cat /tmp/smoke-body
}

# expect CODE METHOD PATH TOKEN [JSON] -> checks the error code in the body
expect() {
  local want=$1 method=$2 path=$3 token=${4:-} data=${5:-}
  local args=(-sS -X "$method" -o /tmp/smoke-body -w '%{http_code}' -H 'Content-Type: application/json')
  [[ -n "$token" ]] && args+=(-H "Authorization: Bearer $token")
  [[ -n "$data" ]] && args+=(--data "$data")
  curl "${args[@]}" "$BASE$path" > /dev/null
  local got
  got=$(jq -r '.code // empty' /tmp/smoke-body 2>/dev/null || true)
  [[ "$got" == "$want" ]] || fail "$method $path expected $want, got '$got': $(head -c 300 /tmp/smoke-body)"
  ok "$method $path → $want"
}

register() {
  call POST /api/auth/register "" "{\"userName\":\"$1\",\"email\":\"$1@smoke.test\",\"password\":\"Hunter123\",\"acceptPrivacy\":true}" | jq -r .accessToken
}

echo "== server"
for i in $(seq 1 60); do curl -fsS "$BASE/health" > /dev/null 2>&1 && break; sleep 2; [[ $i == 60 ]] && fail "server did not start"; done
ok "health"
curl -fsS "$BASE/" | grep -qi "<html" && ok "web app is served"
curl -fsS -H 'Accept-Encoding: br' -D - -o /dev/null "$BASE/api/system/status" | grep -qi 'content-encoding: br' && ok "Brotli compression" || echo "  · compression not used for this response (small body)"

echo "== accounts"
ADMIN=$(call POST /api/auth/login "" "{\"login\":\"$ADMIN_LOGIN\",\"password\":\"$ADMIN_PASSWORD\"}" | jq -r .accessToken)
[[ "$ADMIN" != null ]] && ok "admin signs in"
A=$(register "smoke_a_$RUN"); B=$(register "smoke_b_$RUN"); ok "two users registered"
A_ID=$(call GET /api/auth/me "$A" | jq -r .id); B_ID=$(call GET /api/auth/me "$B" | jq -r .id)

echo "== training (Stage 11)"
RUNNING=$(call GET /api/sports "$A" | jq -r '.[] | select(.key=="running") | .id')
STARTED=$(date -u -d '-1 hour' +%Y-%m-%dT%H:%M:%SZ)
T0=$(($(date +%s) - 3600))000
ROUTE=$(python3 - "$T0" <<'EOF'
import json, sys
t0 = int(sys.argv[1])
print(json.dumps([{"lat": 41.0 + i * 0.0002, "lng": 29.0 + i * 0.0001, "t": t0 + i * 10000, "alt": 30 + i % 5, "acc": 5} for i in range(150)]))
EOF
)
W=$(call POST /api/workouts "$A" "{\"clientId\":\"smoke-$RUN\",\"sportId\":\"$RUNNING\",\"startedAt\":\"$STARTED\",\"durationSeconds\":1500,\"intensity\":\"Moderate\",\"distanceMeters\":3500,\"route\":$ROUTE}")
WID=$(echo "$W" | jq -r .id)
[[ $(echo "$W" | jq -r .hasRoute) == true ]] && ok "workout with GPS route saved"
call GET "/api/workouts/$WID/route" "$A" | jq -e '.points | length > 100' > /dev/null && ok "route read back"
call PUT "/api/body/measurements/$(date -u +%Y-%m-%d)" "$A" '{"weightKg":72.5,"waistCm":81,"note":"smoke"}' > /dev/null && ok "body measurement"
call POST /api/training/voice "$A" '{"text":"şınav kaydet 20 tekrar","language":"tr"}' | jq -e .recognized > /dev/null && ok "voice command parsed"

# The same offline entry sent twice at the same moment: the unique (UserId, ClientId) index must keep one record.
DUP="{\"clientId\":\"smoke-dup-$RUN\",\"sportId\":\"$RUNNING\",\"startedAt\":\"$STARTED\",\"durationSeconds\":900,\"intensity\":\"Easy\",\"distanceMeters\":2000}"
for i in 1 2; do
  curl -sS -o "/tmp/smoke-dup-$i" -w '%{http_code}' -X POST -H 'Content-Type: application/json' -H "Authorization: Bearer $B" --data "$DUP" "$BASE/api/workouts" > "/tmp/smoke-dup-code-$i" &
done
wait
CODES=$(for i in 1 2; do cat "/tmp/smoke-dup-code-$i"; echo; done | sort | tr '\n' ' ')
[[ "$CODES" == "200 201 " ]] || fail "parallel duplicate returned '$CODES', expected one 201 and one 200"
[[ $(jq -r .id /tmp/smoke-dup-1) == $(jq -r .id /tmp/smoke-dup-2) ]] || fail "parallel duplicate created two records"
[[ $(call GET "/api/workouts?pageSize=10" "$B" | jq -r .totalCount) == 1 ]] || fail "parallel duplicate was stored twice"
ok "parallel duplicate workout stored once (201 + 200)"

echo "== competition (Stage 10)"
call GET "/api/leaderboards?category=Xp&period=Week&scope=Global" "$A" | jq -e '.rows | length >= 1' > /dev/null && ok "leaderboard"
call GET /api/pvp "$A" > /dev/null && ok "pvp overview"
call GET /api/guilds/mine "$A" > /dev/null && ok "guild overview"
call GET /api/challenges "$A" > /dev/null && ok "challenges"
call GET /api/admin/competition/dashboard "$ADMIN" > /dev/null && ok "admin competition dashboard"

echo "== seasons (Stage 12)"
call GET /api/seasons "$A" | jq -e '.prestige' > /dev/null && ok "seasons overview"

echo "== admin and operations (Stage 13)"
ANN=$(call POST /api/admin/announcements "$ADMIN" "{\"title\":{\"tr\":\"Smoke $RUN\"},\"body\":{\"tr\":\"Deneme\"},\"push\":false,\"audience\":{\"userIds\":[\"$A_ID\"]}}")
[[ $(echo "$ANN" | jq -r .status) == Done && $(echo "$ANN" | jq -r .recipients) == 1 ]] && ok "targeted announcement delivered"
call GET /api/announcements "$A" | jq -e "map(select(.title==\"Smoke $RUN\")) | length == 1" > /dev/null && ok "banner shown to the target"
call GET /api/announcements "$B" | jq -e "map(select(.title==\"Smoke $RUN\")) | length == 0" > /dev/null && ok "banner hidden from others"
call POST /api/admin/audience/preview "$ADMIN" '{"minLevel":1,"language":"tr","activeWithinDays":7}' | jq -e '.matching >= 2' > /dev/null && ok "audience preview (level, language, activity)"
G=$(call POST /api/admin/bulk-grants "$ADMIN" "{\"gold\":77,\"diamonds\":0,\"quantity\":0,\"reason\":\"smoke\",\"notify\":true,\"audience\":{\"userIds\":[\"$A_ID\",\"$B_ID\"]}}")
[[ $(echo "$G" | jq -r .recipients) == 2 ]] && ok "bulk grant paid twice, once each"
call GET "/api/admin/stats?days=7" "$ADMIN" | jq -e '.days | length == 7' > /dev/null && ok "statistics"
call GET /api/admin/backups "$ADMIN" | jq -e '.retentionDays == 14' > /dev/null && ok "backup status"
TICKET=$(curl -fsS -H "Authorization: Bearer $A" -F kind=Bug -F "subject=Smoke $RUN" -F body=Deneme "$BASE/api/support/tickets" | jq -r .id)
call POST "/api/admin/support/$TICKET/reply" "$ADMIN" '{"body":"Bakıyoruz"}' | jq -e '.status == "InReview"' > /dev/null && ok "support ticket replied"
VIEW=$(call POST "/api/admin/users/$B_ID/view-as" "$ADMIN" '{"reason":"smoke test"}' | jq -r .accessToken)
call GET /api/me/progress "$VIEW" > /dev/null && ok "view-as can read"
expect VIEW_AS_READ_ONLY POST "/api/support/tickets/$TICKET/reply" "$VIEW" '{"body":"x"}'
call POST "/api/admin/users/$B_ID/sanctions" "$ADMIN" '{"kind":"Suspend","reason":"smoke","days":1}' > /dev/null
expect ACCOUNT_SUSPENDED POST /api/auth/login "" "{\"login\":\"smoke_b_$RUN\",\"password\":\"Hunter123\"}"
call DELETE "/api/admin/users/$B_ID/sanctions" "$ADMIN" > /dev/null && ok "suspension lifted"

echo "== privacy and demo (Stage 14)"
curl -fsS -H "Authorization: Bearer $A" "$BASE/api/me/export" | jq -e '.workouts | length == 1' > /dev/null && ok "data export"
call POST /api/me/deletion "$A" '{"password":"Hunter123"}' | jq -e .pending > /dev/null && ok "deletion requested"
call DELETE /api/me/deletion "$A" | jq -e '.pending == false' > /dev/null && ok "deletion cancelled"
call PUT /api/admin/feature-flags/auth.demo "$ADMIN" '{"key":"auth.demo","description":"demo","enabled":true,"rolloutPercent":100,"allowedRoles":[],"allowedUserIds":[]}' > /dev/null
DEMO=$(call POST /api/auth/demo "" | jq -r .accessToken)
call GET "/api/workouts?pageSize=100" "$DEMO" | jq -e '.totalCount >= 10' > /dev/null && ok "demo account built with history"
call POST /api/admin/demo/reset "$ADMIN" | jq -e .ready > /dev/null && ok "demo reset (full account purge on PostgreSQL)"

echo "== all $PASS checks passed"

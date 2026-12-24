#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Does the previous release start again with the same settings, the same database and the same key ring after a newer one ran?
# Starts OLD, sets up the owner over the unix socket, then starts NEW, then OLD again, and asks each run for the session of the
# cookie issued at the setup; the last run also signs in with password and authenticator code, which reads a secret the key ring
# protects. Between the first two runs, on the key ring the old release wrote, the new build's --check-key-ring must answer "yes"
# (exit 0) with the same certificate and "no" with another one, and leave the key ring unchanged. It works in a temporary folder and a database it creates and drops; it never touches an installation.
# Linux, not as part of a deploy. Needs: dotnet, curl, openssl, oathtool, python3, createdb and dropdb (PGHOST, PGUSER, PGPASSWORD).
#
# Usage: rollback-probe.sh <published API folder of the previous release> <published API folder of the new release>

set -euo pipefail

[[ $# -eq 2 && -f "$1/CogiArt.Auditus.Api.dll" && -f "$2/CogiArt.Auditus.Api.dll" ]] \
  || { echo "Usage: rollback-probe.sh <old publish folder> <new publish folder>" >&2; exit 2; }
old="$(realpath "$1")"
new="$(realpath "$2")"

readonly host="auditus.example.org"
readonly password="rollback-probe-password-4c1a"
readonly database="auditus_rollback_probe_$$"
work="$(mktemp -d)"
pid=""
created=""

cleanup() {
  [[ -z "$pid" ]] || kill "$pid" 2>/dev/null || true
  [[ -z "$created" ]] || dropdb --force "$database" || true
  rm -rf -- "$work"
}
trap cleanup EXIT

mkdir -m 0750 "$work/run"
mkdir "$work/data"
openssl req -x509 -newkey rsa:3072 -nodes -days 2 -subj "/CN=Auditus rollback probe" \
  -keyout "$work/key.pem" -out "$work/cert.pem" 2>/dev/null
openssl pkcs12 -export -inkey "$work/key.pem" -in "$work/cert.pem" -passout pass: -out "$work/certificate.pfx"
openssl req -x509 -newkey rsa:3072 -nodes -days 2 -subj "/CN=Auditus rollback probe other" \
  -keyout "$work/other-key.pem" -out "$work/other-cert.pem" 2>/dev/null
openssl pkcs12 -export -inkey "$work/other-key.pem" -in "$work/other-cert.pem" -passout pass: -out "$work/other.pfx"
createdb "$database"
created=1

export ASPNETCORE_ENVIRONMENT=Production
export Auditus__Deployment__Mode=Internet
export Auditus__Deployment__PublicOrigin="https://$host"
export Urls="http://unix:$work/run/api.sock"
export Security__KeyRingPath="$work/data/keyring"
export Security__KeyRingCertificatePath="$work/certificate.pfx"
export ConnectionStrings__Default="Host=${PGHOST:-localhost};Port=${PGPORT:-5432};Database=$database;Username=${PGUSER:-postgres};Password=${PGPASSWORD:-}"
export Auditus__PollingEnabled=false
export Helpers__SupervisorEnabled=false
export Helpers__DataPath="$work/data/helpers"
export Auditus__Speech__LocalSttUrl="http://127.0.0.1:9/"

api() {
  curl -sS --unix-socket "$work/run/api.sock" -H "Host: $host" -H "X-Forwarded-Proto: https" -H "X-Forwarded-For: 198.51.100.7" \
    -H "Sec-Fetch-Site: same-origin" -H "X-Auditus-Request: 1" -H "Content-Type: application/json" "$@"
}

field() { python3 -c 'import json, sys; print(json.load(sys.stdin)[sys.argv[1]])' "$1"; }

start() {
  rm -f "$work/run/api.sock"
  ( cd "$1" && exec dotnet CogiArt.Auditus.Api.dll ) >"$work/$2.log" 2>&1 &
  pid=$!
  for _ in $(seq 120); do
    kill -0 "$pid" 2>/dev/null || break
    if api -f -o /dev/null "http://auditus/api/session" 2>/dev/null; then return 0; fi
    sleep 1
  done
  echo "FAIL: $2 did not start." >&2
  tail -n 40 "$work/$2.log" >&2
  exit 1
}

stop() {
  kill "$pid"
  wait "$pid" 2>/dev/null || true
  pid=""
}

signed_in() {
  [[ "$(api -H "Cookie: $cookie" http://auditus/api/session | field state)" == "SignedIn" ]] \
    || { echo "FAIL: $1 does not accept the session." >&2; exit 1; }
  echo "ok: $1 accepts the session."
}

key_ring_state() { ( cd "$Security__KeyRingPath" && find . -type f -exec sha256sum {} + | sort -k2 ); }

# check_key_ring <certificate> <expected answer> <expected exit code>
check_key_ring() {
  local answer status=0 before
  before="$(key_ring_state)"
  answer="$(cd "$new" && Security__KeyRingCertificatePath="$1" dotnet CogiArt.Auditus.Api.dll --check-key-ring)" || status=$?
  [[ "$answer" == "$2" && $status -eq $3 ]] \
    || { echo "FAIL: the key ring check answers '$answer' (exit $status), expected '$2' (exit $3)." >&2; exit 1; }
  [[ "$(key_ring_state)" == "$before" ]] || { echo "FAIL: the key ring check changed the key ring." >&2; exit 1; }
  echo "ok: the key ring check answers $2 and leaves the key ring as it is."
}

start "$old" old-first
code="$(cat "$work/data/setup-code.txt")"
enrolment="$(api -X POST -d "{\"setupCode\":\"$code\"}" http://auditus/api/session/setup/authenticator)"
secret="$(field secret <<<"$enrolment")"
enrolment_id="$(field enrolmentId <<<"$enrolment")"
cookie="$(api -D - -o /dev/null -X POST \
  -d "{\"password\":\"$password\",\"setupCode\":\"$code\",\"enrolmentId\":\"$enrolment_id\",\"totpCode\":\"$(oathtool -b --totp "$secret")\"}" \
  http://auditus/api/session/setup | sed -n 's/^[Ss]et-[Cc]ookie: \(__Host-auditus_session=[^;]*\).*/\1/p' | head -n1)"
[[ -n "$cookie" ]] || { echo "FAIL: the setup gave no session." >&2; exit 1; }
signed_in old-first
stop

compgen -G "$Security__KeyRingPath/key-*.xml" >/dev/null || { echo "FAIL: the previous release wrote no key." >&2; exit 1; }
check_key_ring "$work/certificate.pfx" yes 0
check_key_ring "$work/other.pfx" no 1

start "$new" new
signed_in new
stop

start "$old" old-again
signed_in old-again
sleep 31
status="$(api -o /dev/null -w '%{http_code}' -X POST \
  -d "{\"password\":\"$password\",\"totpCode\":\"$(oathtool -b --totp "$secret")\"}" http://auditus/api/session/login)"
[[ "$status" == "204" ]] || { echo "FAIL: sign-in after switching back answers $status." >&2; exit 1; }
echo "ok: the previous release signs in after switching back."
stop

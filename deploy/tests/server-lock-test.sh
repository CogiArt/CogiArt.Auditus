#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests the shared lock of the server scripts without a server: copies of install-release.sh and auditus-reset-owner work in a
# temporary folder (their fixed paths are rewritten, the root check is removed) and every command that would touch the system is a
# stub. A first call is held open inside its systemd-run; meanwhile a second one must refuse and change nothing.
#
# Usage: server-lock-test.sh   (Linux with flock, no root, nothing outside its temporary folder is written)

set -euo pipefail

deploy="$(cd "$(dirname "$0")/.." && pwd)"
work="$(mktemp -d)"
holder=""
trap 'touch "$work/gate"; [[ -z "$holder" ]] || wait "$holder" || true; rm -rf -- "$work"' EXIT

readonly release="auditus-20000101-000000-aaaaaaaaaa"
readonly lock="$work/run/kc/auditus.lock"
readonly refusal="nothing was changed"

mkdir -p "$work/stubs" "$work/opt/auditus/releases" "$work/etc/auditus" "$work/upload" "$work/build/$release/helpers" "$work/lib/auditus"
: > "$work/lib/auditus/run-command.sh"
stub() {
  printf '#!/usr/bin/env bash\n%s\n' "$2" > "$work/stubs/$1"
  chmod +x "$work/stubs/$1"
}
stub chown 'exit 0'
stub systemctl 'echo "systemctl $*" >> "$CALLS"'
stub curl 'exit 0'
stub runuser '[[ "$2" == caddy ]] || exit 1; exit 0'
stub systemd-run 'echo systemd-run >> "$CALLS"
while [[ -n "${GATE:-}" && ! -e "$GATE" ]]; do sleep 0.1; done
echo owner-reset=done'

echo "Auditus__Deployment__PublicOrigin=https://auditus.example.org" > "$work/etc/auditus/auditus.env"
for script in install-release.sh auditus-reset-owner; do
  sed -e "s|/opt/auditus|$work/opt/auditus|g" -e "s|/etc/auditus|$work/etc/auditus|g" -e "s|/usr/local/sbin|$work/sbin|g" \
    -e "s|/usr/local/lib|$work/lib|g" \
    -e "s|/var/lib/auditus|$work/var|g" -e "s|/run/kc|$work/run/kc|g" -e "s|/run/auditus-command|$work/auditus-command|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' \
    "$deploy/$script" > "$work/$script"
done
echo "helper" > "$work/build/$release/helpers/auditus-wa"
printf 'auditus-wa-sha256 %s\n' "$(sha256sum "$work/build/$release/helpers/auditus-wa" | cut -d' ' -f1)" > "$work/build/$release/RELEASE"
tar -czf "$work/upload/$release.tar.gz" -C "$work/build" "$release"
( cd "$work/upload" && sha256sum "$release.tar.gz" > "$release.tar.gz.sha256" )

export PATH="$work/stubs:$PATH" CALLS="$work/calls"
unset KC_LOCK_HELD GATE

# run <script> <arguments>: sets status and output
run() {
  local script="$1"
  shift
  status=0
  output="$(bash "$work/$script" "$@" 2>&1)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "${status:-}" "${output:-}" >&2
  exit 1
}

calls() { wc -l < "$CALLS"; }

refused() {
  local before
  before="$(calls)"
  run "$@"
  [[ $status -ne 0 && "$output" == *"$refusal"* && "$(calls)" == "$before" ]] || fail "$* refuses while another script runs"
}

: > "$CALLS"
GATE="$work/gate" bash "$work/auditus-reset-owner" --confirm > "$work/holder.log" 2>&1 &
holder=$!
for _ in $(seq 100); do
  [[ -s "$CALLS" ]] && break
  sleep 0.1
done
[[ -s "$CALLS" ]] || fail "the first call reaches its command"

refused auditus-reset-owner --confirm
refused install-release.sh "$work/upload/$release.tar.gz"
[[ ! -e "$work/opt/auditus/releases/$release" && ! -e "$work/opt/auditus/current" && -f "$work/upload/$release.tar.gz" ]] \
  || fail "a refused install leaves everything as it was"
refused install-release.sh --rollback

run auditus-reset-owner
[[ $status -eq 0 ]] || fail "the question without --confirm needs no lock"

KC_LOCK_HELD=auditus run auditus-reset-owner --confirm
[[ $status -eq 0 ]] || fail "a script called by the holder of the lock runs"

touch "$work/gate"
wait "$holder" || fail "the first call ends well"
holder=""
[[ -f "$lock" ]] && flock -n "$lock" true || fail "the lock file stays and is free after the script"

run install-release.sh "$work/upload/missing.tar.gz"
[[ $status -ne 0 && "$output" != *"$refusal"* ]] && flock -n "$lock" true || fail "the lock is free after an aborted script"

run install-release.sh "$work/upload/$release.tar.gz"
[[ $status -eq 0 ]] || fail "an install runs when the lock is free"

echo "ok: server script lock"

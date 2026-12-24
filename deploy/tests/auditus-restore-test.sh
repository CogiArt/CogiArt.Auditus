#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests auditus-restore without a server: a copy of the script works in a temporary folder (its fixed paths are rewritten, the root
# check is removed) and every command that would touch the system is a stub that writes down how it was called. Cases: a restore
# that succeeds, a database restore that fails, a command after the restore that fails, and an installed unit without the condition.
#
# Usage: auditus-restore-test.sh   (Linux, no root, nothing outside its temporary folder is written)

set -euo pipefail

here="$(cd "$(dirname "$0")/.." && pwd)"
script="$here/auditus-restore"
unit="$here/systemd/auditus-api.service"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

mkdir "$work/stubs"
stub() {
  printf '#!/usr/bin/env bash\n%s\n' "$2" > "$work/stubs/$1"
  chmod +x "$work/stubs/$1"
}
stub age 'cat "$4"'
stub logger 'exit 0'
stub shred 'rm -f "${@: -1}"'
stub systemctl 'if [[ "$1" == cat ]]; then sed "s|/etc/auditus|$ROOT/etc/auditus|g" "$UNIT"; exit 0; fi
echo "systemctl $*" >> "$ROOT/calls"'
stub runuser '[[ -t 0 ]] || cat > /dev/null
marker=absent; [[ -e "$ROOT/etc/auditus/restore-pending" ]] && marker=present
echo "runuser $* marker=$marker" >> "$ROOT/calls"
[[ "$*" == *pg_restore* ]] && exit "$PG_EXIT"
exit 0'
stub systemd-run 'echo "systemd-run $*" >> "$ROOT/calls"
[[ "$*" == *--check-key-ring* ]] && { echo yes; exit 0; }
exit "$CLEANUP_EXIT"'

# restore <case> <exit code of pg_restore> <exit code of the command> <unit file>; sets status and output
restore() {
  root="$work/$1"
  mkdir -p "$root/opt/auditus/current" "$root/etc/auditus" "$root/root"
  echo "after-restore 1" > "$root/opt/auditus/current/RELEASE"
  : > "$root/calls"
  echo dump > "$root/dump.age"
  echo keyring > "$root/keyring.age"
  echo identity > "$root/identity"
  sed -e "s|/opt/auditus|$root/opt/auditus|g" -e "s|/etc/auditus|$root/etc/auditus|g" \
    -e "s|/root/|$root/root/|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' "$script" > "$root/auditus-restore"
  status=0
  output="$(PATH="$work/stubs:$PATH" ROOT="$root" UNIT="$4" PG_EXIT="$2" CLEANUP_EXIT="$3" \
    bash "$root/auditus-restore" "$root/dump.age" "$root/keyring.age" "$root/identity" 2>&1 < /dev/null)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "$status" "$output" >&2
  cat "$root/calls" >&2
  exit 1
}

marker_exists() { [[ -e "$root/etc/auditus/restore-pending" ]]; }
called() { grep -q -- "$1" "$root/calls"; }

restore succeeds 0 0 "$unit"
[[ $status -eq 0 ]] && ! marker_exists && called "systemctl start auditus-api" || fail "a restore that succeeds starts the API"
called "runuser -u auditus -- pg_restore --clean --if-exists --no-owner --no-privileges --exit-on-error --dbname=auditus marker=present" \
  || fail "the database is restored as auditus, after the marker was written"
! called "postgres" && ! called "--role" || fail "no step with the content of the backup runs as the superuser"
called "runuser -u auditus -- tar " || fail "the key ring archive is unpacked as auditus"

restore database-fails 1 0 "$unit"
[[ $status -ne 0 ]] && marker_exists && ! called "systemctl start" && ! called "--after-restore" \
  || fail "a failed database restore leaves the marker and starts nothing"

restore command-fails 0 1 "$unit"
[[ $status -ne 0 ]] && marker_exists && ! called "systemctl start" \
  || fail "a failed command after the restore leaves the marker and starts nothing"

grep -v '^ConditionPathExists=' "$unit" > "$work/old.service"
restore old-unit 0 0 "$work/old.service"
[[ $status -ne 0 && "$output" == *"Nothing was changed"* ]] && ! marker_exists && [[ ! -s "$root/calls" ]] \
  || fail "with a unit that lacks the condition nothing happens"

echo "ok: auditus-restore"

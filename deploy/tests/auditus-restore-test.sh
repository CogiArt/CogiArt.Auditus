#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests the decisions of auditus-restore without a server: a copy of the script works in a temporary folder (its fixed paths are
# rewritten, the root check is removed), every command that would touch the system is a stub that writes down how it was called, and
# the stub of psql keeps a list of databases in a file, each with its content. Key ring folders are real folders. Cases: a restore that
# succeeds and a second one after it, too little disk space, a dump that does not load, a command after the restore that fails (also what a backup newer than
# the program leads to), one that ends without its last word or with it and a non-zero code, a key ring check with a non-zero code, a swap back that fails, a run that is killed in the middle and the run after it, a failure after such a run,
# and an installed unit without the condition. The run against a real PostgreSQL and systemd is auditus-restore-server.sh.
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
stub df 'printf "Filesystem 1024-blocks Used Available Capacity Mounted\nfs 0 0 %s 0%% /\n" "${FREE_KB:-999999999}"'
stub shred 'rm -f "${@: -1}"'
stub date 'n="$(cat "$ROOT/stamp" 2>/dev/null || echo 20260101000000)"; echo "$((n + 1))" | tee "$ROOT/stamp"'
stub systemctl 'if [[ "$1" == cat ]]; then sed "s|/etc/auditus|$ROOT/etc/auditus|g" "$UNIT"; exit 0; fi
echo "systemctl $*" >> "$ROOT/calls"'
stub runuser 'user="$2"; shift 3
if [[ "$1" == env ]]; then shift; while [[ "$1" == -i || "$1" == *=* ]]; do shift; done; fi
marker=absent; [[ -e "$ROOT/etc/auditus/restore-pending" ]] && marker=present
echo "$user $* marker=$marker" >> "$ROOT/calls"
case "$1" in
  psql) exec fake-psql "${@: -1}" ;;
  pg_restore)
    content="$(cat)"
    [[ "$PG_EXIT" == 0 ]] || exit "$PG_EXIT"
    name="${@: -1}"; name="${name#--dbname=}"
    sed -i "s|^$name .*|$name $content|" "$ROOT/databases" ;;
  *) exec "$@" ;;
esac'
stub fake-psql 'sql="$1"; list="$ROOT/databases"
read -r -a names <<< "$(grep -o "\"[^\"]*\"" <<< "$sql" | tr -d "\"" | tr "\n" " ")"
case "$sql" in
  "SELECT pg_database_size"*) echo 10485760 ;;
  "SHOW data_directory") echo "$ROOT" ;;
  "CREATE DATABASE"*) echo "${names[0]} empty" >> "$list" ;;
  "DROP DATABASE"*) sed -i "/^${names[0]} /d" "$list" ;;
  "BEGIN;"*)
    count="$(($(cat "$ROOT/renames" 2>/dev/null || echo 0) + 1))"; echo "$count" > "$ROOT/renames"
    [[ "$count" != "$FAIL_RENAME" ]] || exit 1
    sed -i -e "s|^${names[0]} |${names[1]} |" -e "s|^${names[2]} |${names[3]} |" "$list" ;;
  "SELECT datname"*) sed -n "s/^\(auditus_\(before\|failed\|new\)_[0-9]*\) .*/\1/p" "$list" | sort ;;
esac'
stub systemd-run 'echo "systemd-run $*" >> "$ROOT/calls"
[[ "$*" == *--check-key-ring* ]] && { echo yes; exit "${KEY_EXIT:-0}"; }
case "$CLEANUP_EXIT" in
  0) echo "Ended:"; echo "after-restore=done" ;;
  silent) echo "Ended:"; exit 0 ;;
  done-but-failed) echo "after-restore=done"; exit 1 ;;
  kill) kill -9 "$(cat "$ROOT/pid")" "$PPID" 2>/dev/null; exit 1 ;;
  *) exit "$CLEANUP_EXIT" ;;
esac'

# server <case>: a server with a running installation and one backup; sets root
server() {
  root="$work/$1"
  mkdir -p "$root/opt/auditus/current" "$root/etc/auditus" "$root/root" "$root/var/lib/auditus/keyring" "$root/backup/keyring"
  echo "after-restore 1" > "$root/opt/auditus/current/RELEASE"
  echo "auditus live" > "$root/databases"
  echo live > "$root/var/lib/auditus/keyring/key.xml"
  echo backup > "$root/backup/keyring/key.xml"
  echo backup > "$root/dump.age"
  tar -C "$root/backup" -cf "$root/keyring.age" keyring
  sed -e "s|/opt/auditus|$root/opt/auditus|g" -e "s|/etc/auditus|$root/etc/auditus|g" -e "s|/var/lib/auditus|$root/var/lib/auditus|g" \
    -e "s|/root/|$root/root/|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' "$script" > "$root/auditus-restore"
}

# restore <exit code of pg_restore> <exit code of the command, or silent, done-but-failed, kill> [number of the rename that fails] [unit file]
restore() {
  : > "$root/calls"
  rm -f "$root/renames"
  echo identity > "$root/identity"
  status=0
  output="$(PATH="$work/stubs:$PATH" ROOT="$root" UNIT="${4:-$unit}" PG_EXIT="$1" CLEANUP_EXIT="$2" FAIL_RENAME="${3:-0}" FREE_KB="${FREE_KB:-}" KEY_EXIT="${KEY_EXIT:-}" \
    bash -c 'echo $$ > "$ROOT/pid"; exec bash "$@"' _ "$root/auditus-restore" "$root/dump.age" "$root/keyring.age" "$root/identity" 2>&1 < /dev/null)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "$status" "$output" >&2
  cat "$root/calls" "$root/databases" >&2
  exit 1
}

marker_exists() { [[ -e "$root/etc/auditus/restore-pending" ]]; }
called() { grep -q -- "$1" "$root/calls"; }
database() { sed -n "s/^$1 //p" "$root/databases"; }
ring() { cat "$root/var/lib/auditus/keyring/key.xml" 2>/dev/null || true; }
count_databases() { grep -c "^auditus_$1_" "$root/databases" || true; }
count_folders() { find "$root/var/lib/auditus" -maxdepth 1 -name "keyring.$1-*" | wc -l | tr -d ' '; }
restored() { [[ "$(database auditus)" == backup && "$(ring)" == backup ]]; }
as_before() { [[ "$(database auditus)" == live && "$(ring)" == live ]]; }

server succeeds
restore 0 0
[[ $status -eq 0 ]] && restored && ! marker_exists && called "systemctl start auditus-api" || fail "a restore that succeeds"
[[ "$(count_databases before)" == 1 && "$(count_folders before)" == 1 && "$output" == *"database auditus_before_"* \
  && "$output" == *"keyring.before-"* ]] || fail "the old database and key ring are kept and listed"
called "auditus pg_restore -h /var/run/postgresql --no-owner --no-privileges --exit-on-error --dbname=auditus_new_.*marker=absent" \
  || fail "the dump is loaded as auditus into a new database before the API stops"
called "auditus tar -xf .*marker=absent" || fail "the key ring archive is unpacked as auditus before the API stops"
! called "postgres pg_restore" && ! called "postgres tar" || fail "no step with the content of the backup runs as the superuser"
[[ "$output" != *"$root/identity"* && ! -e "$root/identity" ]] || fail "the identity file is shredded"
restore 0 0
[[ $status -eq 0 ]] && restored && [[ "$(count_databases before)" == 2 && "$(count_folders before)" == 2 ]] \
  || fail "a second restore keeps the states of both runs"

server load-fails
restore 1 0
[[ $status -ne 0 ]] && as_before && ! marker_exists && ! called "systemctl stop" \
  && [[ "$(grep -c . "$root/databases")" == 1 && "$(count_folders new)" == 0 ]] || fail "a dump that does not load changes nothing"

server disk-full
FREE_KB=1000 restore 0 0
[[ $status -ne 0 && "$output" == *"Not enough free space"* ]] && as_before && ! marker_exists && ! called "systemctl stop" \
  && ! called "CREATE DATABASE" && ! called "pg_restore" || fail "without room nothing is created"

server command-fails
restore 0 1
[[ $status -ne 0 ]] && as_before && ! marker_exists && called "systemctl start auditus-api" \
  && [[ "$(count_databases failed)" == 1 && "$(count_folders failed)" == 1 ]] \
  || fail "a failed command after the restore swaps back and starts the API"
restore 0 0
[[ $status -eq 0 ]] && restored || fail "a restore after a swap back"

# What systemd-run reports for a command ended by SIGTERM: exit code 0 and no last word.
for outcome in silent done-but-failed; do
  server "$outcome"
  restore 0 "$outcome"
  [[ $status -ne 0 && "$output" != *"Restored."* ]] && as_before && ! marker_exists && called "systemctl start auditus-api" \
    && [[ -e "$root/identity" && "$(count_databases failed)" == 1 && "$(count_folders failed)" == 1 ]] \
    || fail "the command's last word and exit code are both required ($outcome)"
done

server key-check-fails
KEY_EXIT=1 restore 0 0
[[ $status -ne 0 ]] && as_before && ! marker_exists && ! called "--after-restore" || fail "the key ring check needs exit code 0"

server swap-back-fails
restore 0 1 2
[[ $status -ne 0 && "$output" == *"could not be undone"* ]] && marker_exists && ! called "systemctl start" \
  || fail "a swap back that fails leaves the marker"

server interrupted
restore 0 kill
[[ $status -ne 0 ]] && marker_exists && restored && ! called "systemctl start" || fail "a killed run leaves the marker"
restore 0 0
[[ $status -eq 0 ]] && restored && ! marker_exists && called "systemctl start auditus-api" || fail "the run after a killed one"

server fails-after-interrupted
restore 0 kill
sed -i "s/^auditus backup$/auditus half/" "$root/databases"
restore 0 1
[[ $status -ne 0 && "$(database auditus)" == half ]] && marker_exists && ! called "systemctl start" \
  || fail "a failure after an unfinished run keeps the marker and the API stopped"

server old-unit
grep -v '^ConditionPathExists=' "$unit" > "$work/old.service"
restore 0 0 0 "$work/old.service"
[[ $status -ne 0 && "$output" == *"Nothing was changed"* ]] && as_before && ! marker_exists && [[ ! -s "$root/calls" ]] \
  || fail "with a unit that lacks the condition nothing happens"

echo "ok: auditus-restore"

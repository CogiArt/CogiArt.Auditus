#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests the decisions of auditus-restore without a server: a copy of the script works in a temporary folder (its fixed paths are
# rewritten, the root check is removed), every command that would touch the system is a stub that writes down how it was called, and
# the stub of psql keeps a list of databases in a file, each with its content. Key ring folders are real folders. Cases: a restore that
# succeeds and a second one after it, too little disk space, a dump that does not load, a command after the restore that fails (also what a backup newer than
# the program leads to), one that ends without its last word or with it and a non-zero code, a key ring check with a non-zero code, a swap back that fails, a run that is killed in the middle and the run after it, a failure after such a run,
# an installed unit without the condition or not yet read by systemd, a rename that happens although psql reports an error, a
# state that cannot be read, a signal to the script while the command runs (also with a command unit that does not end), a held
# server lock, a command another script left behind, a release with and without the pairing commands, a sign-in that is being moved, the note after a move nobody could be asked about, a
# restore-pending that is a dead link and backup.sh while a restore is unfinished. The run against a real PostgreSQL and systemd is auditus-restore-server.sh.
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
stub age 'if [[ "$1" == --encrypt ]]; then cat > "${@: -1}"; else cat "$4"; fi'
stub pg_dump 'echo dump'
stub getent 'exit 2'
stub logger 'exit 0'
stub install 'mkdir -p "${@: -1}"'
stub flock '[[ -z "${FLOCK_EXIT:-}" ]] || exit "$FLOCK_EXIT"
if [[ -n "${ROOT:-}" ]]; then mkdir "$ROOT/lock-taken" 2>/dev/null; else exit 0; fi'
stub sync 'marker=absent; [[ -e "$ROOT/etc/auditus/restore-pending" ]] && marker=present
echo "sync $* marker=$marker" >> "$ROOT/calls"'
stub df 'printf "Filesystem 1024-blocks Used Available Capacity Mounted\nfs 0 0 %s 0%% /\n" "${FREE_KB:-999999999}"'
stub shred 'rm -f "${@: -1}"'
stub date 'n="$(cat "$ROOT/stamp" 2>/dev/null || echo 20260101000000)"; echo "$((n + 1))" | tee "$ROOT/stamp"'
stub systemctl 'state="$(cat "$ROOT/command-unit" 2>/dev/null || echo inactive)"
case "$1" in
  cat) sed "s|/etc/auditus|$ROOT/etc/auditus|g" "$UNIT"; exit 0 ;;
  show) echo "${RELOAD:-no}"; exit 0 ;;
  is-active) echo "$state"; [[ "$state" == active ]] && exit 0; exit 3 ;;
esac
echo "systemctl $*" >> "$ROOT/calls"
[[ "$1 $2" != "stop kc-command-auditus-"* ]] || exit "${LEFTOVER_EXIT:-0}"
if [[ "$1 $2" == "stop auditus-restore-command.service" ]]; then
  [[ -z "${STOP_FAILS:-}" ]] || exit 1
  echo inactive > "$ROOT/command-unit"
fi'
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
  "SELECT 1 FROM pg_database"*) echo 1 ;;
  "SELECT pg_database_size"*) echo 10485760 ;;
  "SHOW data_directory") echo "$ROOT" ;;
  "CREATE DATABASE"*) echo "${names[0]} empty" >> "$list" ;;
  "DROP DATABASE"*) sed -i "/^${names[0]} /d" "$list" ;;
  "BEGIN;"*)
    count="$(($(cat "$ROOT/renames" 2>/dev/null || echo 0) + 1))"; echo "$count" > "$ROOT/renames"
    [[ "$count" != "$FAIL_RENAME" ]] || exit 1
    echo rename >> "$ROOT/calls"
    sed -i -e "s|^${names[0]} |${names[1]} |" -e "s|^${names[2]} |${names[3]} |" "$list"
    [[ "$count" != "${LIE_RENAME:-}" ]] || exit 1 ;;
  "SELECT datname FROM pg_database WHERE datname IN"*)
    [[ -z "${STATE_FAILS:-}" ]] || exit 1
    for name in $(tr -c "a-z0-9_" "\n" <<< "$sql" | grep "^auditus"); do
      if grep -q "^$name " "$list"; then echo "$name"; fi
    done ;;
  "SELECT datname"*) sed -n "s/^\(auditus_\(before\|failed\|new\)_[0-9]*\) .*/\1/p" "$list" | sort ;;
esac'
stub late-start 'sleep 5
if [[ -n "$1" && ! -e "$1" ]]; then echo refused-late >> "$2/calls"; else echo started-late >> "$2/calls"; sed -i "s|^auditus .*|auditus touched|" "$2/databases"; fi'
stub systemd-run 'echo "systemd-run $*" >> "$ROOT/calls"
[[ "$*" == *--check-key-ring* ]] && { echo yes; exit "${KEY_EXIT:-0}"; }
[[ "$*" == *--forget-same-server* ]] && exit "${FORGET_EXIT:-0}"
case "$CLEANUP_EXIT" in
  0) echo "Ended:"; echo "after-restore=done" ;;
  silent) echo "Ended:"; exit 0 ;;
  done-but-failed) echo "after-restore=done"; exit 1 ;;
  late)
    condition="$(sed -n "s/.*--property=ConditionPathExists=\([^ ]*\).*/\1/p" <<< "$*")"
    # systemd registering the start only after the signal: it runs the unit when its condition still holds then.
    nohup late-start "$condition" "$ROOT" > /dev/null 2>&1 < /dev/null &
    kill -INT "$(cat "$ROOT/pid")"
    for _ in $(seq 50); do sleep 0.1; done ;;
  INT|TERM)
    echo active > "$ROOT/command-unit"
    kill "-$CLEANUP_EXIT" "$(cat "$ROOT/pid")"
    for _ in $(seq 50); do sleep 0.1; done
    echo "after-restore=done" ;;
  kill) kill -9 "$(cat "$ROOT/pid")" "$PPID" 2>/dev/null; exit 1 ;;
  *) exit "$CLEANUP_EXIT" ;;
esac'

# server <case>: a server with a running installation and one backup; sets root
server() {
  root="$work/$1"
  mkdir -p "$root/opt/auditus/current" "$root/etc/auditus" "$root/root" "$root/var/lib/auditus/keyring" "$root/backup/keyring"
  echo "after-restore 1" > "$root/opt/auditus/current/RELEASE"
  mkdir -p "$root/sbin"
  printf '#!/usr/bin/env bash\nmarker=absent; [[ -e "$ROOT/etc/auditus/restore-pending" ]] && marker=present\necho "backup $* marker=$marker" >> "$ROOT/calls"\nexit "${BACKUP_EXIT:-0}"\n' > "$root/sbin/auditus-backup"
  chmod +x "$root/sbin/auditus-backup"
  echo "auditus live" > "$root/databases"
  echo live > "$root/var/lib/auditus/keyring/key.xml"
  echo backup > "$root/backup/keyring/key.xml"
  echo backup > "$root/dump.age"
  tar -C "$root/backup" -cf "$root/keyring.age" keyring
  sed -e "s|/opt/auditus|$root/opt/auditus|g" -e "s|/etc/auditus|$root/etc/auditus|g" -e "s|/var/lib/auditus|$root/var/lib/auditus|g" \
    -e "s|/root/|$root/root/|g" -e "s|/usr/local/sbin/auditus-backup|$root/sbin/auditus-backup|g" -e "s|/usr/local/sbin/auditus-owner|$root/sbin/auditus-owner|g" -e "s|/run/kc|$root/run/kc|g" -e "s|/usr/local/lib|$root/lib|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' "$script" > "$root/auditus-restore"
}

# restore <exit code of pg_restore> <exit code of the command, or silent, done-but-failed, kill> [number of the rename that fails] [unit file]
restore() {
  : > "$root/calls"
  rm -rf "$root/lock-taken"
  rm -f "$root/renames"
  echo identity > "$root/identity"
  status=0
  output="$(PATH="$work/stubs:$PATH" ROOT="$root" UNIT="${4:-$unit}" PG_EXIT="$1" CLEANUP_EXIT="$2" FAIL_RENAME="${3:-0}" FREE_KB="${FREE_KB:-}" KEY_EXIT="${KEY_EXIT:-}" \
    LIE_RENAME="${LIE_RENAME:-}" STATE_FAILS="${STATE_FAILS:-}" STOP_FAILS="${STOP_FAILS:-}" FLOCK_EXIT="${FLOCK_EXIT:-}" RELOAD="${RELOAD:-}" BACKUP_EXIT="${BACKUP_EXIT:-}" \
    bash -c 'echo $$ > "$ROOT/pid"; exec bash "$@"' _ "$root/auditus-restore" "${dump_of_restore:-$root/dump.age}" "$root/keyring.age" "$root/identity" 2>&1 < /dev/null)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "$status" "$output" >&2
  cat "$root/calls" "$root/databases" >&2
  exit 1
}

marker_exists() { [[ -e "$root/etc/auditus/restore-pending" ]]; }
called() { grep -q -- "$1" "$root/calls"; }
# The script stops commands left behind before its other checks; nothing else was called.
stopped_leftovers_only() { [[ "$(cat "$root/calls")" == "systemctl stop kc-command-auditus-*.service" ]]; }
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
[[ $status -ne 0 ]] && as_before && ! marker_exists && ! called "systemctl stop auditus-api" \
  && [[ "$(grep -c . "$root/databases")" == 1 && "$(count_folders new)" == 0 ]] || fail "a dump that does not load changes nothing"

server disk-full
FREE_KB=1000 restore 0 0
[[ $status -ne 0 && "$output" == *"Not enough free space"* ]] && as_before && ! marker_exists && ! called "systemctl stop auditus-api" \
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

server order
restore 0 0
line() { grep -n -m1 -- "$1" "$root/calls" | cut -d: -f1; }
[[ $status -eq 0 ]] && (( $(line "backup pre-deploy marker=absent") < $(line "sync .*marker=present") \
  && $(line "sync .*marker=present") < $(line "systemctl stop auditus-api") && $(line "systemctl stop auditus-api") < $(line "^rename") )) \
  || fail "backup, marker on disk, stop of the API and rename in this order"
[[ "$output" == *"passkeys and authenticator"* ]] || fail "the last line names passkeys and authenticator apps"

server leftover-commands
restore 0 0
[[ $status -eq 0 && "$(head -n 1 "$root/calls")" == "systemctl stop kc-command-auditus-*.service" && -e "$root/lock-taken" ]] && restored \
  || fail "commands an interrupted script left behind are stopped first, under the lock"

server leftover-does-not-end
LEFTOVER_EXIT=1 restore 0 0
[[ $status -ne 0 && "$output" == *"could not be stopped; nothing was changed"* && "$(grep -c . "$root/calls")" == 1 ]] && as_before && ! marker_exists \
  || fail "a leftover command that does not end stops the restore before it changes anything"

# moving_server <case> <answer> <exit code>: the installed release has the commands of the move and answers this
moving_server() {
  server "$1"
  mkdir -p "$root/opt/auditus/current/deploy"
  printf 'RELEASE_COMMANDS=owner-mark owner-handover\r\n' > "$root/opt/auditus/current/deploy/app.conf"
  printf '#!/usr/bin/env bash\necho "asked $*" >> "$ROOT/calls"\nprintf "%%b" "%s"\nexit %s\n' "$2" "$3" > "$root/sbin/auditus-owner"
  chmod +x "$root/sbin/auditus-owner"
}
for code in 0 1; do
  moving_server "moving-$code" 'state=running\\n' "$code"
  restore 0 0
  [[ $status -ne 0 && "$output" == *"--move-state"*"--move-back --confirm"* && -e "$root/identity" ]] && as_before && ! marker_exists \
    && ! called "CREATE DATABASE" && ! called "systemctl stop auditus-api" || fail "while the sign-in is being moved nothing is restored ($code)"
done
# The note of a move nobody could be asked about is the last thing a restore says.
move_note="whether the sign-in was being moved"
ends_with_note() { [[ "${output##*$'\n'}" == *"$move_note"*"<house>-owner --owner-import --check"*"account=present"* && "$output" == *"Restored."*"$move_note"* ]]; }
moving_server moved 'state=moved\\n' 0
: > "$root/etc/auditus/sign-in-at-house"
restore 0 0
[[ $status -eq 0 && "$output" != *"no clear answer"* && "$output" != *"$move_note"* ]] && restored && called "asked --move-state" \
  || fail "after the move a restore runs without a note"
moving_server not-moved 'state=none\\n' 0
restore 0 0
[[ $status -eq 0 && "$output" != *"$move_note"* ]] && restored || fail "without a move there is no note"
moving_server moved-without-file 'state=moved\\n' 0
restore 0 0
[[ $status -eq 0 ]] && restored && ends_with_note || fail "a move without the marker file ends with the note"
moving_server move-unclear '' 1
restore 0 0
[[ $status -eq 0 && "$output" == *"no clear answer"* ]] && restored && ends_with_note || fail "without a clear answer the restore goes on and says so"
moving_server move-unclear-fails '' 1
restore 0 1
[[ $status -ne 0 && "$output" != *"$move_note"* ]] && as_before || fail "a restore that is undone has no note"
moving_server move-unfinished 'state=running\\n' 0
: > "$root/etc/auditus/restore-pending"
restore 0 0
[[ $status -eq 0 ]] && restored && ! called "asked" && ends_with_note || fail "after an unfinished restore nobody is asked and the note says it"

# pairing_server <case> <words of RELEASE_COMMANDS>: a server whose installed release lists these commands
pairing_server() {
  server "$1"
  mkdir -p "$root/opt/auditus/current/deploy" "$root/lib/auditus"
  printf 'RELEASE_COMMANDS=%s\n' "$2" > "$root/opt/auditus/current/deploy/app.conf"
  : > "$root/lib/auditus/run-command.sh"
}
forgets="systemd-run .*--property=Type=oneshot .*/bin/bash .*/run-command.sh /usr/bin/dotnet .* --forget-same-server$"

for code in 0 9; do
  pairing_server "pairing-$code" "owner-mark pairing"
  FORGET_EXIT=$code restore 0 0
  [[ $status -eq 0 && "$output" != *"--forget-same-server was not run"* ]] && restored && ! marker_exists && called "$forgets" \
    && (( $(line "--after-restore --confirm") < $(line "--forget-same-server") && $(line "--forget-same-server") < $(line "systemctl start auditus-api") )) \
    || fail "a release with the pairing commands forgets the same server after the restore and before the start ($code)"
done

for words in "" "owner-mark" "owner-mark pairing-later"; do
  pairing_server "no-pairing-${words// /-}" "$words"
  restore 0 0
  [[ $status -eq 0 && "$output" == *"--forget-same-server was not run"* ]] && restored && ! marker_exists && ! called "--forget-same-server" \
    || fail "a release without the pairing commands is never asked and the script says so ('$words')"
done

for code in 1 143; do
  pairing_server "pairing-fails-$code" "pairing"
  FORGET_EXIT=$code restore 0 0
  [[ $status -ne 0 && "$output" != *"Restored."* ]] && as_before && ! marker_exists && called "systemctl start auditus-api" \
    || fail "when the same server cannot be forgotten the restore is undone ($code)"
done

pairing_server pairing-not-ready "pairing"
FORGET_EXIT=4 restore 0 0
[[ $status -ne 0 && "$output" == *"found the database not ready"* && "$output" != *"Restored."* ]] && as_before && ! marker_exists \
  && called "systemctl start auditus-api" && (( $(line "--after-restore --confirm") < $(line "--forget-same-server") )) \
  || fail "a database that is not ready for the pairing command has a message of its own and undoes the restore"

pairing_server pairing-no-wrapper "pairing"
rm "$root/lib/auditus/run-command.sh"
restore 0 0
[[ $status -ne 0 && "$output" == *"run-command.sh is missing"* ]] && as_before && ! marker_exists && stopped_leftovers_only \
  || fail "without run-command.sh a release with the pairing commands changes nothing"

server backup-fails
BACKUP_EXIT=1 restore 0 0
[[ $status -eq 0 && "$output" == *"could not be backed up"* ]] && restored || fail "a failed backup of the present state is named"

for renamed in 1 2; do
  server "lie-$renamed"
  if [[ $renamed == 1 ]]; then LIE_RENAME=1 restore 0 0; else LIE_RENAME=2 restore 0 1; fi
  [[ $status -ne 0 ]] && as_before && ! marker_exists && called "systemctl start auditus-api" \
    || fail "a rename that happened although psql reports an error is seen ($renamed)"
done

server state-unreadable
STATE_FAILS=1 restore 0 1
[[ $status -ne 0 && "$output" == *"could not be undone"* ]] && marker_exists && ! called "systemctl start" \
  && [[ "$(count_databases new)" == 0 && "$(count_databases before)" == 1 ]] || fail "a state that cannot be read starts nothing"

for signal in INT TERM; do
  server "signal-$signal"
  restore 0 "$signal"
  [[ $status -ne 0 && "$output" != *"Restored."* ]] && as_before && ! marker_exists && called "systemctl start auditus-api" \
    && (( $(line "stop auditus-restore-command") < $(line "start auditus-api") )) \
    && [[ "$(grep -c '^rename' "$root/calls")" == 2 ]] \
    && (( $(line "stop auditus-restore-command") < $(grep -n '^rename' "$root/calls" | tail -n1 | cut -d: -f1) )) \
    || fail "a signal to the script ends the command's unit before the swap back ($signal)"
done

server late-start
restore 0 late
[[ $status -ne 0 ]] && as_before && ! marker_exists || fail "a signal before the unit is registered swaps back"
for _ in $(seq 100); do
  called "late$" && break
  sleep 0.2
done
called "systemd-run .*--property=ConditionPathExists=$root/root/auditus-restore\." && called "^refused-late" && as_before \
  || fail "a unit that starts after the signal is refused and the old database stays untouched"

server unit-does-not-end
STOP_FAILS=1 restore 0 INT
[[ $status -ne 0 && "$output" == *"could not be stopped"* ]] && marker_exists && restored && ! called "systemctl start" \
  && [[ "$(grep -c '^rename' "$root/calls")" == 1 ]] || fail "a command unit that does not end leaves everything and the marker"
restore 0 0
[[ $status -ne 0 && "$output" == *"Nothing was changed"* ]] && ! called "pg_restore" \
  || fail "while the command unit of an earlier run is running nothing happens"

server locked
FLOCK_EXIT=1 restore 0 0
[[ $status -ne 0 && "$output" == *"nothing was changed"* ]] && as_before && ! marker_exists && [[ ! -s "$root/calls" ]] \
  || fail "while another server script holds the lock nothing happens"

server not-reloaded
RELOAD=yes restore 0 0
[[ $status -ne 0 && "$output" == *"daemon-reload"* ]] && as_before && ! marker_exists && stopped_leftovers_only \
  || fail "with a unit systemd has not read nothing happens"

real_backup() {
  mkdir -p "$root/srv/auditus/backups"
  echo key > "$root/etc/auditus/backup-recipient.txt"
  sed -e "s|/etc/auditus|$root/etc/auditus|g" -e "s|/srv/auditus|$root/srv/auditus|g" -e "s|/var/lib/auditus|$root/var/lib/auditus|g" \
    -e "s|/run/kc|$root/run/kc|g" "$here/backup.sh" > "$root/sbin/auditus-backup"
}

server old-backup
real_backup
old="$root/srv/auditus/backups/auditus-nightly-20000101T000000Z.dump.age"
cp "$root/dump.age" "$old"
touch -d "40 days ago" "$old"
cp "$old" "$root/dump.age"
dump_of_restore="$old"
restore 0 0
[[ $status -eq 0 ]] && restored && [[ -f "$old" ]] && compgen -G "$root/srv/auditus/backups/auditus-pre-deploy-*.dump.age" > /dev/null \
  || fail "the backup before a restore is written under the restore's lock and removes no old one"
dump_of_restore=""
status=0
output="$(PATH="$work/stubs:$PATH" ROOT="$root" bash "$root/sbin/auditus-backup" nightly 2>&1)" || status=$?
[[ $status -ne 0 && "$output" == *"Another Auditus server script is running"* && "$output" == *"No backup was written."* && -f "$old" ]] \
  || fail "the nightly backup fails and says so while another script holds the lock"
rmdir "$root/lock-taken"
status=0
output="$(PATH="$work/stubs:$PATH" ROOT="$root" bash "$root/sbin/auditus-backup" nightly 2>&1)" || status=$?
[[ $status -eq 0 && ! -e "$old" ]] || fail "the nightly backup runs when the lock is free and prunes after its own time"

# auditus-install-release holds the same lock and calls the real backup.sh; the archive is not one, so it ends after the backup.
server install-takes-backup
real_backup
mkdir -p "$root/lib/auditus"
: > "$root/lib/auditus/run-command.sh"
: > "$root/calls"
echo "Auditus__Deployment__PublicOrigin=https://auditus.example.org" > "$root/etc/auditus/auditus.env"
sed -e "s|/opt/auditus|$root/opt/auditus|g" -e "s|/etc/auditus|$root/etc/auditus|g" -e "s|/usr/local/sbin|$root/sbin|g" \
  -e "s|/run/kc|$root/run/kc|g" -e "s|/usr/local/lib|$root/lib|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' "$here/install-release.sh" > "$root/install-release.sh"
chmod +x "$root/sbin/auditus-backup"
archive="$root/auditus-20000101-000000-aaaaaaaaaa.tar.gz"
echo "not an archive" > "$archive"
( cd "$root" && sha256sum "$(basename "$archive")" > "$archive.sha256" )
status=0
output="$(PATH="$work/stubs:$PATH" ROOT="$root" bash "$root/install-release.sh" "$archive" 2>&1)" || status=$?
[[ "$output" != *"Another Auditus server script"* ]] && compgen -G "$root/srv/auditus/backups/auditus-pre-deploy-*.dump.age" > /dev/null \
  || fail "the backup of an install is not locked out by the install's own lock"
rm -rf "$root/srv/auditus/backups"
mkdir -p "$root/lock-taken"
status=0
output="$(PATH="$work/stubs:$PATH" ROOT="$root" bash "$root/install-release.sh" "$archive" 2>&1)" || status=$?
[[ $status -ne 0 && "$output" == *"Another Auditus server script is running"* && ! -e "$root/srv/auditus/backups" ]] \
  || fail "an install does nothing while another script holds the lock"

server backup-unfinished
sed -e "s|/etc/auditus|$root/etc/auditus|g" -e "s|/run/kc|$root/run/kc|g" "$here/backup.sh" > "$root/backup.sh"
: > "$root/etc/auditus/restore-pending"
status=0
output="$(PATH="$work/stubs:$PATH" AUDITUS_BACKUP_DIR="$root/backups" bash "$root/backup.sh" nightly 2>&1)" || status=$?
[[ $status -ne 0 && "$output" == *"restore is not finished"* && ! -e "$root/backups" ]] || fail "no backup while a restore is unfinished"
rm "$root/etc/auditus/restore-pending"
ln -s "$root/gone" "$root/etc/auditus/restore-pending" 2>/dev/null || true
if [[ -L "$root/etc/auditus/restore-pending" ]]; then
  status=0
  output="$(PATH="$work/stubs:$PATH" AUDITUS_BACKUP_DIR="$root/backups" bash "$root/backup.sh" nightly 2>&1)" || status=$?
  [[ $status -ne 0 && "$output" == *"restore is not finished"* && ! -e "$root/backups" ]] \
    || fail "no backup while the restore marker is a dead link"
elif [[ "$(uname -s)" == Linux ]]; then
  fail "no link can be created"
else
  echo "skipped: a restore marker that is a dead link (no link can be created here)"
fi

# Git Bash on Windows makes a copy instead of a link when the user may not create links.
server dead-marker
ln -s "$root/gone" "$root/etc/auditus/restore-pending" 2>/dev/null || true
if [[ -L "$root/etc/auditus/restore-pending" ]]; then
  restore 0 1
  [[ $status -ne 0 ]] && marker_exists && ! called "systemctl start" && ! called "^backup " \
    || fail "a mark of an unfinished restore that is a dead link counts"
else
  [[ "$(uname -s)" != Linux ]] || fail "no link can be created"
  echo "skipped: a restore-pending that is a dead link (no link can be created here)"
fi

server old-unit
grep -v '^ConditionPathExists=' "$unit" > "$work/old.service"
restore 0 0 0 "$work/old.service"
[[ $status -ne 0 && "$output" == *"Nothing was changed"* ]] && as_before && ! marker_exists && stopped_leftovers_only \
  || fail "with a unit that lacks the condition nothing happens"

echo "ok: auditus-restore"

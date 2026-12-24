#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests what auditus-reset-owner takes for success, without a server: a copy works in a temporary folder (its fixed paths are
# rewritten, the root check is removed) and systemd-run is a stub that prints and ends as told. A confirmed reset counts only with
# exit code 0 and the last line owner-reset=done. The lock is tested by server-lock-test.sh, so it is a stub here.
#
# Usage: reset-owner-test.sh   (no root, nothing outside its temporary folder is written)

set -euo pipefail

script="$(cd "$(dirname "$0")/.." && pwd)/auditus-reset-owner"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

mkdir "$work/stubs"
stub() {
  printf '#!/usr/bin/env bash\n%s\n' "$2" > "$work/stubs/$1"
  chmod +x "$work/stubs/$1"
}
stub install 'exit 0'
stub flock 'exit 0'
stub systemctl 'case "$1" in
  is-active) if [[ -e "$ACTIVE" ]]; then echo activating; else echo inactive; exit 3; fi ;;
  stop) echo "$2" >> "$STOPPED"
    [[ -e "$(sed -n "s/^--property=ConditionPathExists=//p" "$CALL")" ]] && echo "started too late" >> "$STOPPED"
    [[ -z "${STOP_FAILS:-}" ]] || exit 1
    rm -f "$ACTIVE" ;;
esac'
stub systemd-run 'printf "%s\n" "$@" > "$CALL"
while [[ -n "${GATE:-}" && ! -e "$GATE" ]]; do sleep 0.1; done
[[ -z "${ECHO_INPUT:-}" ]] || cat
printf "%b" "$RESET_OUTPUT"; exit "$RESET_EXIT"'

mkdir -p "$work/run/kc" "$work/lib/auditus"
: > "$work/lib/auditus/run-command.sh"
export CALL="$work/call" ACTIVE="$work/active" STOPPED="$work/stopped"
unset GATE ECHO_INPUT STOP_FAILS
sed -e "s|/run/kc|$work/run/kc|g" -e "s|/usr/local/lib|$work/lib|g" -e "s|/run/auditus-command|$work/auditus-command|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' "$script" > "$work/reset-owner.sh"

# run <output of the command> <its exit code> <arguments>: sets status and output
run() {
  local printed="$1" code="$2"
  shift 2
  status=0
  output="$(PATH="$work/stubs:$PATH" RESET_OUTPUT="$printed" RESET_EXIT="$code" bash "$work/reset-owner.sh" "$@" 2>&1)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "$status" "$output" >&2
  exit 1
}

# reported <output> <exit code> <case>: a confirmed reset that must end as an error, with the command's output still shown
reported() {
  run "$1" "$2" --confirm
  [[ $status -ne 0 && "$output" == *"did not report success"* && "$output" != *"Now: systemctl restart"* ]] || fail "$3"
  [[ "$output" == *"Database: auditus"* ]] || fail "$3: the output is shown"
}

reported 'Database: auditus\n' 0 "exit 0 without the line is an error"
reported 'Database: auditus\nowner-reset=done\n' 1 "the line with a non-zero exit code is an error"
reported 'Database: auditus\nowner-reset=done\nsomething after it\n' 0 "the line must be the last one"

run 'Database: auditus\nowner-reset=done\n' 0 --confirm
[[ $status -eq 0 && "$output" == *"Now: systemctl restart auditus-api"* ]] || fail "exit 0 with the line succeeds"
grep -qx -- '--property=Type=oneshot' "$CALL" && grep -qx -- '--property=TimeoutStartSec=900' "$CALL" \
  && [[ "$(grep -A2 -x /bin/bash "$CALL")" == "/bin/bash"$'\n'"$work/lib/auditus/run-command.sh"$'\n'"/usr/bin/dotnet" ]] \
  || fail "the command runs behind the shell, in a unit that counts a signal as a failure"

run 'An owner exists.\n' 0
[[ $status -eq 0 && "$output" == *"An owner exists."* && "$output" != *"Now:"* ]] || fail "the question needs no line"

run 'An owner exists.\n' 3
[[ $status -eq 3 ]] || fail "the question passes the exit code on"

grep -q -- '^--unit=kc-command-auditus-' "$CALL" || fail "the unit has the name the shared scripts stop"

head -c 200000 /dev/zero | tr '\0' 'x' > "$work/sent"
ECHO_INPUT=1 RESET_OUTPUT='\nowner-reset=done\n' RESET_EXIT=0 PATH="$work/stubs:$PATH" \
  bash "$work/reset-owner.sh" --confirm < "$work/sent" > "$work/received"
[[ "$(head -n 1 "$work/received")" == "$(cat "$work/sent")" ]] || fail "standard input reaches the command and its whole output is shown"

# interrupted <signal> <exit code> <the script and its arguments>: a signal while the command runs; sets status and output
interrupted() {
  local signal="$1" script pid
  shift 2
  rm -f "$CALL" "$STOPPED"
  : > "$ACTIVE"
  # With job control the script gets SIGINT as from a terminal; without it a background job ignores that signal.
  set -m
  GATE="$work/never" bash "$@" > "$work/interrupted.log" 2>&1 &
  pid=$!
  set +m
  for _ in $(seq 100); do
    [[ ! -s "$CALL" ]] || break
    sleep 0.1
  done
  kill -s "$signal" "$pid"
  status=0
  wait "$pid" || status=$?
  output="$(cat "$work/interrupted.log")"
}

for case in "HUP 129" "INT 130" "TERM 143"; do
  read -r signal code <<< "$case"
  PATH="$work/stubs:$PATH" RESET_OUTPUT="" RESET_EXIT=0 interrupted "$signal" "$code" "$work/reset-owner.sh" --confirm
  unit="$(sed -n 's/^--unit=//p' "$CALL")"
  [[ $status -eq $code && "$unit" == kc-command-auditus-*.service && "$(cat "$STOPPED")" == "$unit" && ! -e "$ACTIVE" ]] \
    || fail "$signal stops the own unit, after its start condition is gone, and ends with $code"
  [[ "$output" == *"aborted"* && "$output" == *"is open"* && "$output" != *"othing was changed"* ]] \
    || fail "$signal: the text says that the outcome is open"
  compgen -G "$work/auditus-command.*" > /dev/null && fail "$signal: the temporary folder is gone"
done
PATH="$work/stubs:$PATH" STOP_FAILS=1 interrupted TERM 143 "$work/reset-owner.sh" --confirm
[[ $status -eq 143 && "$output" == *"could not be stopped"* && "$output" == *"systemctl stop kc-command-auditus-"* ]] \
  || fail "a command that cannot be stopped is named"
rm -f "$ACTIVE"

rm "$work/lib/auditus/run-command.sh" "$CALL"
run 'Database: auditus\nowner-reset=done\n' 0 --confirm
[[ $status -ne 0 && "$output" == *"run-command.sh is missing; nothing was changed"* && ! -e "$CALL" ]] || fail "without the shell nothing runs"

echo "ok: auditus-reset-owner"

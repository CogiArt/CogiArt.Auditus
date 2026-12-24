#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests run-command.sh without systemd: exit codes, arguments, standard input and output pass through unchanged, and a stop is never
# reported as a success, also when the command itself answers it with 0. SIGINT is not tested: a shell ignores it in a background job.
#
# Usage: run-command-test.sh   (Linux, no root, nothing outside its temporary folder is written)

set -euo pipefail

runner="$(cd "$(dirname "$0")/.." && pwd)/run-command.sh"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

fail() {
  printf 'FAIL: %s\n' "$1" >&2
  exit 1
}

for code in 0 1 7; do
  status=0
  bash "$runner" bash -c "exit $code" || status=$?
  [[ $status -eq $code ]] || fail "the exit code $code passes through (got $status)"
done

[[ "$(bash "$runner" printf '%s|' 'two words' '*' '')" == 'two words|*||' ]] || fail "the arguments pass through unchanged"

head -c 65536 /dev/urandom > "$work/sent"
bash "$runner" cat < "$work/sent" | cat > "$work/received"
cmp -s "$work/sent" "$work/received" || fail "standard input and output pass through byte by byte"

kind="$(bash "$runner" readlink /proc/self/fd/1 | cat)"
[[ "$kind" == pipe:* ]] || fail "a pipe stays a pipe for the command (got $kind)"
bash "$runner" readlink /proc/self/fd/1 > "$work/kind"
[[ "$(cat "$work/kind")" == "$work/kind" ]] || fail "a file stays a file for the command"

# stopped <case> <signal> <who gets it: shell, command or both> <the command's own answer to the signal>
stopped() {
  local shell command status=0
  rm -f -- "$work/started"
  bash "$runner" bash -c "$4 echo \$\$ > '$work/started.next'; mv '$work/started.next' '$work/started'; for _ in \$(seq 100); do sleep 0.1; done" &
  shell=$!
  for _ in $(seq 100); do
    [[ ! -e "$work/started" ]] || break
    sleep 0.1
  done
  [[ -e "$work/started" ]] || fail "$1: the command did not start"
  command="$(cat "$work/started")"
  # As systemd does it, the signal reaches every process of the unit; the shell first, so its trap is what counts.
  [[ "$3" == command ]] || kill -s "$2" "$shell"
  [[ "$3" == shell ]] || kill -s "$2" "$command"
  wait "$shell" || status=$?
  [[ $status -ne 0 ]] || fail "$1: reported as a success"
  [[ "$3" == command || $status -eq 143 ]] || fail "$1: ends with 143 (got $status)"
}

stopped "a stop of the whole unit" TERM both ""
stopped "a hang-up of the whole unit" HUP both ""
stopped "a stop the command answers with 0" TERM both "trap 'exit 0' TERM;"
stopped "a stop of the shell alone, the command ends well" TERM shell ""
stopped "a stop of the command alone" TERM command ""

echo "ok: run-command.sh"

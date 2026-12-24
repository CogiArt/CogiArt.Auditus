#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Runs run-command.sh in real transient units with the type and the time limits of the Auditus commands: a unit that is stopped, and one
# that reaches its time limit, never look like a success, and exit codes and a pipe on standard output pass through. For a throwaway
# CI runner only, never for a server.
#
# Usage (as root): run-command-systemd.sh

set -euo pipefail

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
work="$(mktemp -d /opt/auditus-run-command.XXXXXX)"
readonly unit="auditus-run-command-test-$$"
trap 'systemctl stop "$unit" 2>/dev/null || true; rm -rf -- "$work"' EXIT
install -m 0755 "$(cd "$(dirname "$0")/.." && pwd)/run-command.sh" "$work/run-command.sh"

fail() {
  printf 'FAIL: %s\n' "$1" >&2
  exit 1
}

# in_unit <time limit in seconds> <command>...
in_unit() {
  local limit="$1"
  shift
  systemd-run --quiet --wait --pipe --collect --unit="$unit" --property=Type=oneshot --property=TimeoutStartSec="$limit" \
    --property=TimeoutStopSec=5 /bin/bash "$work/run-command.sh" "$@"
}

for code in 0 7; do
  status=0
  in_unit 60 /bin/bash -c "exit $code" || status=$?
  [[ $status -eq $code ]] || fail "the exit code $code passes through (got $status)"
done

kind="$(in_unit 60 readlink /proc/self/fd/1 | cat)"
[[ "$kind" == pipe:* ]] || fail "a pipe stays a pipe (got $kind)"

in_unit 60 /bin/bash -c "trap 'exit 0' TERM; touch '$work/started'; for _ in \$(seq 300); do sleep 0.1; done" &
runner=$!
for _ in $(seq 100); do
  [[ ! -e "$work/started" ]] || break
  sleep 0.1
done
[[ -e "$work/started" ]] || fail "the command did not start"
systemctl stop "$unit"
status=0
wait "$runner" || status=$?
[[ $status -ne 0 ]] || fail "a stopped unit is reported as a success"

status=0
in_unit 2 /bin/bash -c "trap 'exit 0' TERM; for _ in \$(seq 300); do sleep 0.1; done" || status=$?
[[ $status -ne 0 ]] || fail "a unit that reached its time limit is reported as a success"

echo "ok: run-command.sh under systemd"

#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests auditus-house-hosts without a server: a copy works in a temporary folder (its fixed paths are rewritten, the root check and the
# owner of the written files are removed) and systemctl is a stub that records its calls.
#
# Usage: auditus-house-hosts-test.sh   (Linux with flock, no root, nothing outside its temporary folder is written)

set -euo pipefail

script="$(cd "$(dirname "$0")/.." && pwd)/auditus-house-hosts"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

readonly name="house.example.org"
readonly hosts="$work/etc/auditus/hosts"
readonly drop_in="$work/etc/systemd/system/auditus-api.service.d/house.conf"

mkdir -p "$work/stubs" "$work/etc/auditus" "$work/run"
printf '#!/usr/bin/env bash\necho "$*" >> "$CALLS"\n[[ "$1" != is-active || -z "${INACTIVE:-}" ]] || exit 3\n' > "$work/stubs/systemctl"
printf '#!/usr/bin/env bash\nexit 0\n' > "$work/stubs/sleep"
chmod +x "$work/stubs/systemctl" "$work/stubs/sleep"
sed -e "s|/etc/auditus|$work/etc/auditus|g" -e "s|/etc/systemd|$work/etc/systemd|g" -e "s|/etc/nsswitch.conf|$work/etc/nsswitch.conf|g" \
  -e "s|/run/kc|$work/run/kc|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' -e 's| -o root -g root||g' -e 's|^chown root:root .*|true|' "$script" > "$work/auditus-house-hosts"
export PATH="$work/stubs:$PATH" CALLS="$work/calls"
unset KC_LOCK_HELD INACTIVE

server() {
  rm -rf -- "$CALLS" "$hosts" "$work/etc/systemd" "$work/etc/auditus/restore-pending"
  : > "$CALLS"
  echo "hosts: files dns" > "$work/etc/nsswitch.conf"
}
run() {
  status=0
  output="$(bash "$work/auditus-house-hosts" "$@" 2>&1)" || status=$?
}
fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "${status:-}" "${output:-}" >&2
  exit 1
}
untouched() { [[ $status -ne 0 && ! -e "$hosts" && ! -e "$drop_in" && ! -s "$CALLS" ]] || fail "$1"; }

server
for bad in "" localhost "house" "HOUSE.example.org" "house.example.org other.example.org" "house.example.org;id" "-x"; do
  run "$bad"
  untouched "'$bad' is no host name"
done
run "$name" extra
untouched "one name only"

server
echo "hosts: dns files" > "$work/etc/nsswitch.conf"
run "$name"
untouched "the file has to win over the name service"

server
: > "$work/etc/auditus/restore-pending"
run "$name"
untouched "not while a restore is unfinished"

server
run "$name"
[[ $status -eq 0 ]] || fail "the way is set up"
[[ "$(cat "$hosts")" == "127.0.0.1 localhost
::1 localhost ip6-localhost ip6-loopback
127.0.0.1 $name" ]] || fail "only the localhost lines and the name of the house"
[[ "$(stat -c %a "$hosts")" == 644 ]] || fail "the service can read the file"
grep -qx "BindReadOnlyPaths=$hosts:/etc/hosts" "$drop_in" || fail "the drop-in binds the file, without a leading dash"
[[ "$(cat "$CALLS")" == "daemon-reload
restart auditus-api
is-active --quiet auditus-api" ]] || fail "reload, restart, check"

INACTIVE=1 run "$name"
[[ $status -eq 1 && "$output" == *"--remove"* ]] || fail "a service that does not run names the way back"

run --remove
[[ $status -eq 0 && ! -e "$drop_in" && ! -e "$hosts" ]] || fail "the way back removes both"

echo "ok: auditus-house-hosts"

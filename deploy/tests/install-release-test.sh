#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests install-release.sh without a server: a copy of the script works in a temporary folder (its fixed paths are rewritten, the root
# check is removed) and every command that would touch the system is a stub. Cases: first installation with a passing and with a
# failing health check, an update with an empty key ring, the answers "no" and none, a check that systemd-run cannot run or that
# ends badly after its answer, an update with a failing health check, an update after a failed first installation, an installation beside a "current" link that leads nowhere,
# a switch to a release that does not know derived sessions (stop, end them, switch, start; nothing starts when that fails), a switch to
# a release that does not limit the access of other apps while such access is valid. The
# SQL itself runs against a real database in DerivedSessionReleaseSwitchTests and AppAccessReleaseSwitchTests. The
# properties of the real systemd-run call are tested by key-ring-check-systemd.sh.
#
# Usage: install-release-test.sh   (Linux, no root, nothing outside its temporary folder is written)

set -euo pipefail

script="$(cd "$(dirname "$0")/.." && pwd)/install-release.sh"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

# Git Bash on Windows makes a copy instead of a link when the user may not create links; everything here is about the "current" link.
mkdir "$work/probe"
ln -s "$work/probe" "$work/link-probe" 2>/dev/null || true
if [[ ! -L "$work/link-probe" ]]; then
  [[ "$(uname -s)" != Linux ]] || { echo "FAIL: no link can be created" >&2; exit 1; }
  echo "skipped: install-release.sh (no link can be created here)"
  exit 0
fi
rm "$work/link-probe"
rmdir "$work/probe"

readonly first="auditus-20000101-000000-aaaaaaaaaa"
readonly second="auditus-20000102-000000-bbbbbbbbbb"
readonly third="auditus-20000103-000000-cccccccccc"

mkdir "$work/stubs"
stub() {
  printf '#!/usr/bin/env bash\n%s\n' "$2" > "$work/stubs/$1"
  chmod +x "$work/stubs/$1"
}
stub chown 'exit 0'
stub flock 'exit 0'
stub install 'mkdir -p "${@: -1}"'
stub sleep 'exit 0'
# A stop of leftover commands is written to $STOPPED only; every other call also to $CALLS.
stub systemctl 'echo "$*" >> "$STOPPED"
if [[ "$*" == "stop kc-command-auditus-"* ]]; then
  [[ -z "${STOP_FAILS:-}" ]]
  exit
fi
echo "systemctl $*" >> "$CALLS"
[[ "$1" != stop ]] || exit "$STOP_EXIT"'
export STOPPED="$work/stopped"
export CALL="$work/call"
stub systemd-run 'printf "%s\n" "$@" > "$CALL"
case "$KEY_RING_ANSWER" in
  unstartable) echo "Failed to start transient service unit." >&2; exit 1 ;;
  hung) echo yes; exit 1 ;;
  empty) echo empty; exit 2 ;;
  no) echo no; exit 1 ;;
  *) echo "$KEY_RING_ANSWER" ;;
esac'
stub curl 'exit "$HEALTH_EXIT"'
stub runuser '[[ "$2" != caddy ]] || exit "$HEALTH_EXIT"
if [[ "$*" == *"-d auditus -c"*"auditus.app_access"* ]]; then
  echo "${ACCESS_ANSWER-0 0}"
  exit "${ACCESS_EXIT:-0}"
fi
if [[ "$*" == *"-d auditus -c"*"auditus.shared_ai"* ]]; then
  echo "${SHARED_ANSWER-0}"
  exit 0
fi
[[ "$*" == *"-d auditus -c"*"UPDATE public.owner_session"* ]] || exit 1
echo "sessions ended while current is $(basename "$(readlink "$CURRENT")")" >> "$CALLS"
exit "$SQL_EXIT"'
export STOP_EXIT=0 SQL_EXIT=0

fresh_server() {
  root="$work/$1"
  export CALLS="$root/calls" CURRENT="$root/opt/auditus/current"
  mkdir -p "$root/opt/auditus/releases" "$root/etc/auditus" "$root/upload" "$root/lib/auditus"
  : > "$root/lib/auditus/run-command.sh"
  echo "Auditus__Deployment__PublicOrigin=https://auditus.example.org" > "$root/etc/auditus/auditus.env"
  sed -e "s|/opt/auditus|$root/opt/auditus|g" -e "s|/etc/auditus|$root/etc/auditus|g" \
    -e "s|/usr/local/sbin|$root/sbin|g" -e "s|/usr/local/lib|$root/lib|g" -e "s|/var/lib/auditus|$root/var|g" -e "s|/run/kc|$root/run/kc|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' \
    "$script" > "$root/install-release.sh"
}

# install <release name> <answer of the key ring check> <exit code of the health check>; sets status and output. When app_conf is set, the
# release carries it as deploy/app.conf; release_lines are further lines of its RELEASE.
app_conf=""
release_lines=""
install_release() {
  local build="$work/build"
  rm -rf -- "$build"
  mkdir -p "$build/$1/helpers" "$build/$1/api"
  echo "helper" > "$build/$1/helpers/auditus-wa"
  if [[ -n "$app_conf" ]]; then
    mkdir -p "$build/$1/deploy"
    printf '%b' "$app_conf" > "$build/$1/deploy/app.conf"
  fi
  printf 'auditus-wa-sha256 %s\nkeyring-check 1\n' "$(sha256sum "$build/$1/helpers/auditus-wa" | cut -d' ' -f1)" > "$build/$1/RELEASE"
  printf '%b' "$release_lines" >> "$build/$1/RELEASE"
  tar -czf "$root/upload/$1.tar.gz" -C "$build" "$1"
  ( cd "$root/upload" && sha256sum "$1.tar.gz" > "$1.tar.gz.sha256" )
  status=0
  output="$(PATH="$work/stubs:$PATH" KEY_RING_ANSWER="$2" HEALTH_EXIT="$3" \
    env -u KC_LOCK_HELD bash "$root/install-release.sh" "$root/upload/$1.tar.gz" 2>&1)" || status=$?
}

roll_back() {
  status=0
  output="$(PATH="$work/stubs:$PATH" HEALTH_EXIT=0 bash "$root/install-release.sh" --rollback 2>&1)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "$status" "$output" >&2
  exit 1
}

current_is() { [[ "$(readlink -e "$root/opt/auditus/current")" == "$(readlink -e "$root/opt/auditus/releases/$1")" ]]; }

fresh_server first-ok
install_release "$first" empty 0
[[ $status -eq 0 ]] && current_is "$first" || fail "a first installation with an empty key ring installs"
grep -q -- '^--unit=kc-command-auditus-' "$CALL" || fail "the unit has the name the shared scripts stop"

install_release "$second" empty 0
[[ $status -ne 0 ]] && current_is "$first" && [[ ! -e "$root/opt/auditus/releases/$second" ]] \
  || fail "an update with an empty key ring changes nothing"

# refused <answer> <text the message must hold>: an update that must change nothing
refused() {
  install_release "$second" "$1" 0
  [[ $status -ne 0 && "$output" == *"$2"* && "$output" == *"nothing was switched"* ]] && current_is "$first" \
    && [[ ! -e "$root/opt/auditus/releases/$second" ]] || fail "an update with the key ring answer '$1' changes nothing"
}

refused no "cannot use the key ring"
refused "" "gave no answer"
refused unstartable "gave no answer"
refused hung "gave no answer"

install_release "$second" yes 1
[[ $status -ne 0 && "$output" == *"Switched back to $first."* ]] && current_is "$first" \
  || fail "an update with a failing health check switches back"

fresh_server first-unhealthy
install_release "$first" empty 1
[[ $status -ne 0 && "$output" == *"There is no earlier version"* && "$output" != *"Switched back"* ]] && current_is "$first" \
  || fail "a first installation with a failing health check keeps the new release and says so"

install_release "$second" yes 0
[[ $status -eq 0 ]] && current_is "$second" \
  || fail "after such an installation, a release that answers yes (the key is there) installs"

fresh_server leftover
rm -f "$STOPPED" "$CALL"
install_release "$first" empty 0
[[ $status -eq 0 && "$(head -n 1 "$STOPPED")" == "stop kc-command-auditus-*.service" ]] \
  || fail "a command left behind is stopped before anything else"
rm -f "$CALL"
STOP_FAILS=1 install_release "$second" yes 0
[[ $status -ne 0 && "$output" == *"could not be stopped; nothing was changed"* && ! -e "$CALL" \
  && ! -e "$root/opt/auditus/releases/$second" ]] && current_is "$first" || fail "without that stop an install changes nothing"
STOP_FAILS=1 roll_back
[[ $status -ne 0 && "$output" == *"could not be stopped; nothing was changed"* ]] && current_is "$first" \
  || fail "without that stop a rollback changes nothing"

fresh_server no-shell
rm "$root/lib/auditus/run-command.sh"
install_release "$first" empty 0
[[ $status -ne 0 && "$output" == *"run-command.sh is missing; nothing was changed"* && ! -e "$root/opt/auditus/releases/$first" \
  && ! -e "$root/opt/auditus/current" && -f "$root/upload/$first.tar.gz" ]] || fail "without the shell an install changes nothing"

fresh_server dangling
ln -s "$root/opt/auditus/releases/gone" "$root/opt/auditus/current"
install_release "$second" empty 0
[[ $status -ne 0 && "$output" == *"nothing was switched"* && ! -e "$root/opt/auditus/releases/$second" ]] \
  && [[ -L "$root/opt/auditus/current" && ! -e "$root/opt/auditus/current" ]] \
  || fail "an empty key ring beside a current link that leads nowhere installs nothing"

fresh_server restore-pending
install_release "$first" empty 0
: > "$root/etc/auditus/restore-pending"
install_release "$second" yes 0
[[ $status -ne 0 && "$output" == *"A restore is not finished"* ]] && current_is "$first" \
  && [[ ! -e "$root/opt/auditus/releases/$second" ]] || fail "nothing is installed while a restore is not finished"
status=0
output="$(PATH="$work/stubs:$PATH" HEALTH_EXIT=0 bash "$root/install-release.sh" --rollback 2>&1)" || status=$?
[[ $status -ne 0 && "$output" == *"A restore is not finished"* ]] && current_is "$first" \
  || fail "no rollback while a restore is not finished"
rm "$root/etc/auditus/restore-pending"
ln -s "$root/gone" "$root/etc/auditus/restore-pending"
install_release "$second" yes 0
[[ $status -ne 0 && "$output" == *"A restore is not finished"* ]] && current_is "$first" \
  || fail "a mark of an unfinished restore that is a dead link counts"
# While the marker file exists only a release that knows it is switched to.
# not_switched <release that stays current> <case>
not_switched() {
  [[ $status -ne 0 && "$output" == *"Do not delete the file"* ]] && current_is "$1" || fail "$2"
}

fresh_server marker
install_release "$first" empty 0
app_conf='RELEASE_COMMANDS=owner-mark\n'
install_release "$second" yes 0
[[ $status -eq 0 ]] && current_is "$second" || fail "without the marker file a release installs as before"
touch -d '2000-01-02' "$root/opt/auditus/releases/$first"

: > "$root/etc/auditus/sign-in-at-house"
roll_back
not_switched "$second" "a rollback to a release without the word changes nothing"
[[ -d "$root/opt/auditus/releases/$first" ]] || fail "a refused rollback keeps the other release"

app_conf='RELEASE_COMMANDS=owner-marked other\n'
install_release "$third" yes 0
not_switched "$second" "an install of a release without the word changes nothing"
[[ ! -e "$root/opt/auditus/releases/$third" ]] || fail "a refused install removes the unpacked folder"

app_conf='RELEASE_COMMANDS=other owner-mark\r\n'
install_release "$third" yes 0
[[ $status -eq 0 ]] && current_is "$third" || fail "a release that lists the word (CRLF) installs"

touch -d '2000-01-01' "$root/opt/auditus/releases/$first"
touch -d '2000-01-02' "$root/opt/auditus/releases/$second"
roll_back
[[ $status -eq 0 ]] && current_is "$second" || fail "a rollback to a release that lists the word works"

fresh_server dead-marker
app_conf=""
ln -s "$root/gone" "$root/etc/auditus/sign-in-at-house"
install_release "$first" empty 0
[[ $status -ne 0 && "$output" == *"Do not delete the file"* && ! -e "$root/opt/auditus/releases/$first" \
  && ! -e "$root/opt/auditus/current" ]] || fail "a marker file that is a dead link counts"

# A release that knows derived sessions says so in RELEASE; before a switch to one that does not they are ended.
readonly knows_derived='derived-sessions 1\n'

# derived_server <name> <lines of the first release> <lines of the second>: both installed, the second is current, the calls are empty.
derived_server() {
  fresh_server "$1"
  app_conf=""
  release_lines="$2"
  install_release "$first" empty 0
  [[ $status -eq 0 && "$(calls)" != *"stop auditus-api"* && "$(calls)" != *"sessions ended"* ]] \
    || fail "$1: a first installation ends nothing"
  release_lines="$3"
  install_release "$second" yes 0
  [[ $status -eq 0 ]] && current_is "$second" || fail "$1: the second release installs"
  : > "$CALLS"
}

calls() { cat "$CALLS"; }

readonly started=$'systemctl restart auditus-stt\nsystemctl restart auditus-api'

derived_server derived-rollback "" "$knows_derived"
roll_back
[[ $status -eq 0 && "$(calls)" == $'systemctl stop auditus-api\nsessions ended while current is '"$second"$'\n'"$started" ]] \
  && current_is "$first" || fail "a rollback stops the API, ends the derived sessions and only then switches and starts"

derived_server derived-sql-error "" "$knows_derived"
SQL_EXIT=3 roll_back
[[ $status -ne 0 && "$output" == *"nothing was switched"* && "$output" == *"auditus-api stays stopped"* && "$(calls)" != *restart* ]] \
  && current_is "$second" || fail "a rollback starts nothing when the derived sessions could not be ended"
: > "$CALLS"
roll_back
[[ $status -eq 0 && "$(calls)" == *"sessions ended"*"restart auditus-api"* ]] && current_is "$first" \
  || fail "the same rollback once more ends them and goes on"

derived_server derived-stop-error "" "$knows_derived"
STOP_EXIT=1 roll_back
[[ $status -ne 0 && "$output" == *"nothing was switched"* && "$(calls)" == "systemctl stop auditus-api" ]] && current_is "$second" \
  || fail "a rollback changes nothing when the API does not stop"

derived_server derived-known "$knows_derived" "$knows_derived"
roll_back
[[ $status -eq 0 && "$(calls)" == "$started" ]] && current_is "$first" || fail "a release that knows derived sessions keeps them"

derived_server derived-unknown "" ""
roll_back
[[ $status -eq 0 && "$(calls)" == "$started" ]] && current_is "$first" || fail "between two releases without them nothing is ended"

derived_server derived-older-archive "" "$knows_derived"
release_lines=""
SQL_EXIT=3 install_release "$third" yes 0
[[ $status -ne 0 && "$output" == *"nothing was switched"* && "$(calls)" != *restart* && ! -e "$root/opt/auditus/releases/$third" ]] \
  && current_is "$second" || fail "an archive without them is not switched to when they could not be ended"
install_release "$third" yes 0
[[ $status -eq 0 && "$(calls)" == *"sessions ended while current is $second"* ]] && current_is "$third" \
  || fail "an archive without them installs after they were ended"

derived_server derived-failed-update "" ""
release_lines="$knows_derived"
SQL_EXIT=3 install_release "$third" yes 1
[[ $status -ne 0 && "$output" != *"Switched back"* && "$output" == *"auditus-api stays stopped"* \
  && "$(calls)" == "$started"$'\nsystemctl stop auditus-api\nsessions ended while current is '"$third" ]] && current_is "$third" \
  || fail "a failed update does not start the earlier release when the derived sessions could not be ended"

derived_server derived-switch-back "" ""
release_lines="$knows_derived"
install_release "$third" yes 1
[[ $status -ne 0 && "$output" == *"Switched back to $second."* && "$(calls)" == *"sessions ended while current is $third"*"restart auditus-api" ]] \
  && current_is "$second" || fail "a failed update ends the derived sessions before the earlier release starts"

# A release that limits tokens of other apps and connections paired by root says so in RELEASE; while such access is valid no switch goes to
# one that does not.
readonly limits_access='derived-sessions 1\napp-access 1\n'

derived_server access-rollback "$knows_derived" "$limits_access"
ACCESS_ANSWER="2 0" roll_back
[[ $status -ne 0 && "$output" == *"other apps: 2. End each with <app>-connect auditus --answer no"* && "$output" != *"--disconnect-all-apps"* && -z "$(calls)" ]] \
  && current_is "$second" || fail "a rollback is refused while tokens for other apps are valid and says that they end in Auditus"
ACCESS_ANSWER="0 1" roll_back
[[ $status -ne 0 && "$output" == *"codes: 1."*"auditus-owner --disconnect-all-apps"* && "$output" != *"connect auditus"* && -z "$(calls)" ]] \
  && current_is "$second" || fail "a rollback is refused while paired apps are connected and names the command that ends them"
ACCESS_ANSWER="1 1" roll_back
[[ $status -ne 0 && "$output" == *"connect auditus"*"--disconnect-all-apps"* ]] && current_is "$second" || fail "both reasons are named"
for answer in "" "ERROR" "0" "0 x"; do
  ACCESS_ANSWER="$answer" roll_back
  [[ $status -ne 0 && "$output" == *"The database did not say"* && -z "$(calls)" ]] && current_is "$second" \
    || fail "a rollback is refused when the database gives no number"
done
ACCESS_EXIT=2 roll_back
[[ $status -ne 0 && "$output" == *"The database did not say"* && -z "$(calls)" ]] && current_is "$second" \
  || fail "a rollback is refused when the question about access fails"
roll_back
[[ $status -eq 0 && "$(calls)" == "$started" ]] && current_is "$first" || fail "a rollback goes on once no access is valid"

derived_server access-known "$limits_access" "$limits_access"
ACCESS_ANSWER="1 1" roll_back
[[ $status -eq 0 ]] && current_is "$first" || fail "a release that limits access is switched to while it is valid"

derived_server access-older-archive "$limits_access" "$limits_access"
release_lines="$knows_derived"
ACCESS_ANSWER="1 0" install_release "$third" yes 0
[[ $status -ne 0 && "$output" == *"nothing was switched"* && -z "$(calls)" && ! -e "$root/opt/auditus/releases/$third" ]] \
  && current_is "$second" || fail "an archive that does not limit access is not installed while it is valid"

derived_server access-switch-back "" "$knows_derived"
release_lines="$limits_access"
ACCESS_ANSWER="0 1" install_release "$third" yes 1
[[ $status -ne 0 && "$output" == *"$third stays installed"* && "$output" != *"Switched back"* && "$(calls)" == "$started" ]] \
  && current_is "$third" || fail "a failed update does not switch back while access is valid"

# A release that knows a model taken over from another app says so in RELEASE; while such a choice is stored no switch goes to one that does
# not, because it would answer with the own providers instead.
readonly knows_shared='derived-sessions 1\napp-access 1\nshared-ai 1\n'

derived_server shared-rollback "$limits_access" "$knows_shared"
SHARED_ANSWER="1" roll_back
[[ $status -ne 0 && "$output" == *"AI settings"*"auditus-owner --forget-shared-ai --confirm"* && -z "$(calls)" ]] && current_is "$second" \
  || fail "a rollback is refused while a model of another app is chosen and says where to switch back"
for answer in "" "ERROR" "x"; do
  SHARED_ANSWER="$answer" roll_back
  [[ $status -ne 0 && "$output" == *"The database did not say"* && -z "$(calls)" ]] && current_is "$second" \
    || fail "a rollback is refused when the database gives no number for the choice"
done
SHARED_ANSWER="0" roll_back
[[ $status -eq 0 && "$(calls)" == "$started" ]] && current_is "$first" || fail "a rollback goes on without a choice"

derived_server shared-known "$knows_shared" "$knows_shared"
SHARED_ANSWER="1" roll_back
[[ $status -eq 0 ]] && current_is "$first" || fail "a release that knows the choice is switched to while it exists"

derived_server shared-older-archive "$knows_shared" "$knows_shared"
release_lines="$limits_access"
SHARED_ANSWER="1" install_release "$third" yes 0
[[ $status -ne 0 && "$output" == *"nothing was switched"* && -z "$(calls)" && ! -e "$root/opt/auditus/releases/$third" ]] \
  && current_is "$second" || fail "an archive that does not know the choice is not installed while it exists"

derived_server shared-switch-back "" "$limits_access"
release_lines="$knows_shared"
SHARED_ANSWER="1" install_release "$third" yes 1
[[ $status -ne 0 && "$output" == *"$third stays installed"* && "$output" != *"Switched back"* && "$(calls)" == "$started" ]] \
  && current_is "$third" || fail "a failed update does not switch back while a choice exists"

# While the sign-in is being moved to another app neither an install nor a rollback switches. The running release is asked only when it
# lists the word.
# moving_server <folder>: the first and the second release are installed, both list the word; the second one is current
moving_server() {
  fresh_server "$1"
  mkdir -p "$root/sbin"
  printf '#!/usr/bin/env bash\necho asked >> "%s"\nprintf "%%b" "${MOVE_ANSWER:-}"\nexit "${MOVE_EXIT:-0}"\n' "$root/asked" > "$root/sbin/auditus-owner"
  chmod +x "$root/sbin/auditus-owner"
  app_conf='RELEASE_COMMANDS=owner-mark owner-handover\n'
  release_lines=""
  install_release "$first" empty 0
  [[ $status -eq 0 && ! -e "$root/asked" ]] || fail "$1: a first installation asks nobody"
  touch -d '2000-01-01' "$root/opt/auditus/releases/$first"
  MOVE_ANSWER='state=none\n' install_release "$second" yes 0
  [[ $status -eq 0 && -e "$root/asked" ]] && current_is "$second" || fail "$1: without a move a release installs"
}

moving_server moving
for code in 0 1; do
  MOVE_ANSWER='state=running\nhandover=0f9b1a52-6c1d-4e0a-8f55-3b7f0c2d9e11\n' MOVE_EXIT=$code install_release "$third" yes 0
  [[ $status -ne 0 && "$output" == *"--move-back --confirm"* && ! -e "$root/opt/auditus/releases/$third" ]] && current_is "$second" \
    || fail "while a move runs an install changes nothing (exit $code of the question)"
done
MOVE_ANSWER='state=running\n' roll_back
[[ $status -ne 0 && "$output" == *"--move-back --confirm"* ]] && current_is "$second" || fail "while a move runs a rollback changes nothing"

MOVE_ANSWER='state=moved\n' install_release "$third" yes 0
[[ $status -eq 0 && "$output" != *"WARNING"* ]] && current_is "$third" || fail "after the move a release installs"

# After the move a release without owner-handover is allowed, with a clear warning; the answer or the marker file says that it has moved.
warned() { [[ "$output" == *"WARNING"*"passkey"*"auditus-owner --move-back is missing"* ]]; }
moving_server moved-install
app_conf='RELEASE_COMMANDS=owner-mark\n'
MOVE_ANSWER='state=moved\n' install_release "$third" yes 0
[[ $status -eq 0 ]] && warned && current_is "$third" || fail "after the move an install of a release without the way back warns"
: > "$root/etc/auditus/sign-in-at-house"
printf 'RELEASE_COMMANDS=owner-mark\n' > "$root/opt/auditus/releases/$second/deploy/app.conf"
touch -d '2000-01-02' "$root/opt/auditus/releases/$second"
roll_back
[[ $status -eq 0 ]] && warned && current_is "$second" || fail "with the marker file a rollback to a release without the way back warns"

moving_server moved-switch-back
printf 'RELEASE_COMMANDS=owner-mark\n' > "$root/opt/auditus/releases/$second/deploy/app.conf"
: > "$root/etc/auditus/sign-in-at-house"
install_release "$third" yes 1
[[ $status -ne 0 && "$output" == *"Switched back"* ]] && warned && current_is "$second" \
  || fail "the switch back after a failed check to a release without the way back warns"

moving_server not-moved
app_conf='RELEASE_COMMANDS=owner-mark\n'
MOVE_ANSWER='state=none\n' install_release "$third" yes 0
[[ $status -eq 0 && "$output" != *"WARNING"* ]] && current_is "$third" || fail "without a move nothing is warned about"

for answer in 'state=none\n:1' ':0' 'state=later\n:0' ':1'; do
  moving_server "unclear-${answer//[^a-z0-9]/-}"
  app_conf='RELEASE_COMMANDS=owner-mark\n'
  MOVE_ANSWER="${answer%:*}" MOVE_EXIT="${answer##*:}" install_release "$third" yes 0
  [[ $status -ne 0 && "$output" == *"gave no clear answer"* && ! -e "$root/opt/auditus/releases/$third" ]] && current_is "$second" \
    || fail "without a clear answer ($answer) a release that does not know a move is not installed"
  app_conf='RELEASE_COMMANDS=owner-mark owner-handover\n'
  MOVE_ANSWER="${answer%:*}" MOVE_EXIT="${answer##*:}" install_release "$third" yes 0
  [[ $status -eq 0 && "$output" == *"gave no clear answer"* ]] && current_is "$third" \
    || fail "without a clear answer ($answer) a release that knows a move installs, with a notice"
done

echo "ok: install-release.sh"

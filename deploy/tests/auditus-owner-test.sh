#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Tests auditus-owner without a server: a copy works in a temporary folder (its fixed paths are rewritten, the root check is removed)
# and systemd-run is a stub that prints and ends as told. Above all: the marker file is deleted only after the last line
# moved-back=done together with exit code 0. Every command group needs its own release word and exactly its arguments, and a pairing
# counts only with its word and exit code 0. The checks for a terminal are replaced, and tested once as they are.
#
# Usage: auditus-owner-test.sh   (Linux with flock, no root, nothing outside its temporary folder is written)

set -euo pipefail

script="$(cd "$(dirname "$0")/.." && pwd)/auditus-owner"
work="$(mktemp -d)"
holder=""
trap 'touch "$work/gate"; [[ -z "$holder" ]] || wait "$holder" || true; rm -rf -- "$work"' EXIT

readonly number="0f9b1a52-6c1d-4e0a-8f55-3b7f0c2d9e11"
readonly marker="$work/etc/auditus/sign-in-at-house"

mkdir -p "$work/stubs" "$work/etc/auditus" "$work/lib/auditus" "$work/opt/auditus/current/deploy" "$work/run"
stub() {
  printf '#!/usr/bin/env bash\n%s\n' "$2" > "$work/stubs/$1"
  chmod +x "$work/stubs/$1"
}
stub systemctl 'case "$1" in
  is-active) if [[ -e "$ACTIVE" ]]; then echo activating; else echo inactive; exit 3; fi ;;
  stop) echo "$2" >> "$STOPPED"
    [[ -e "$(sed -n "s/^--property=ConditionPathExists=//p" "$CALL")" ]] && echo "started too late" >> "$STOPPED"
    [[ -z "${STOP_FAILS:-}" ]] || exit 1
    rm -f "$ACTIVE" ;;
esac'
stub systemd-run 'printf "%s\n" "$@" > "$CALL"
[[ -z "${KIND:-}" ]] || { kind="$(readlink "/proc/$$/fd/1")"; echo "$kind" > "$KIND"; }
while [[ -n "${GATE:-}" && ! -e "$GATE" ]]; do sleep 0.1; done
[[ -z "${ECHO_INPUT:-}" ]] || cat
printf "%b" "${ANSWER:-}"
exit "${ANSWER_EXIT:-0}"'
rewritten() {
  sed -e "s|/opt/auditus|$work/opt/auditus|g" -e "s|/etc/auditus|$work/etc/auditus|g" -e "s|/usr/local/lib|$work/lib|g" \
    -e "s|/run/kc|$work/run/kc|g" -e "s|/run/auditus-command|$work/auditus-command|g" -e 's|\[\[ \$EUID -eq 0 \]\]|true|' "$script"
}
rewritten > "$work/without-terminal"
rewritten | sed -e 's|\[\[ -t 0 && -t 1 \]\]|true|' -e 's|\[\[ -t 1 \]\]|true|' > "$work/auditus-owner"

export PATH="$work/stubs:$PATH" CALL="$work/call" ACTIVE="$work/active" STOPPED="$work/stopped"
unset STOP_FAILS KC_LOCK_HELD KC_COMMAND_SECONDS GATE KIND ECHO_INPUT ANSWER ANSWER_EXIT

server() {
  rm -rf -- "$CALL" "$marker" "$work/etc/auditus/restore-pending" "$work/etc/auditus/hosts" "$work/gate"
  : > "$work/lib/auditus/run-command.sh"
  printf 'RELEASE_COMMANDS=owner-mark pairing connections emergency-link owner-handover\r\n' > "$work/opt/auditus/current/deploy/app.conf"
}

# run <arguments>: sets status and output
run() {
  status=0
  output="$(bash "$work/auditus-owner" "$@" 2>&1)" || status=$?
}

fail() {
  printf 'FAIL: %s (exit %s)\n%s\n' "$1" "${status:-}" "${output:-}" >&2
  exit 1
}

nothing_ran() { [[ $status -eq "$1" && ! -e "$CALL" ]] || fail "$2"; }

server
for arguments in "" "--reset-owner" "--move-state=1" "--check-key-ring" "state"; do
  run $arguments
  nothing_ran 2 "'$arguments' is not passed on"
done

printf 'RELEASE_COMMANDS=owner-mark owner-handover-next\n' > "$work/opt/auditus/current/deploy/app.conf"
run --move-state
nothing_ran 1 "a release that does not list the word is not started"
rm "$work/opt/auditus/current/deploy/app.conf"
run --move-state
nothing_ran 1 "a release without the file is not started"

server
rm "$work/lib/auditus/run-command.sh"
run --move-state
nothing_ran 1 "without the shell nothing runs"

server
ANSWER='state=running\nhandover='"$number"'\n' run --move-state --ask-house
[[ $status -eq 0 && "$output" == "state=running"$'\n'"handover=$number" ]] || fail "the answer passes through"
grep -q -- '^--unit=kc-command-auditus-' "$CALL" || fail "the unit has the name the shared scripts stop"
grep -qx -- '--setenv=Urls=http://unix:/run/auditus/api.sock' "$CALL" || fail "the program sees the listener of the service"
for property in Type=oneshot TimeoutStartSec=900 TimeoutStopSec=10; do
  grep -qx -- "--property=$property" "$CALL" || fail "the unit has $property"
done
[[ "$(tail -n 6 "$CALL")" == "/bin/bash
$work/lib/auditus/run-command.sh
/usr/bin/dotnet
$work/opt/auditus/current/api/CogiArt.Auditus.Api.dll
--move-state
--ask-house" ]] || fail "the program runs behind the shell with the arguments as given"

KC_COMMAND_SECONDS=120 run --move-state
grep -qx -- '--property=TimeoutStartSec=120' "$CALL" || fail "the caller can set the time limit"

for code in 1 2 4 7 8; do
  ANSWER_EXIT=$code run --move-commit "$number"
  [[ $status -eq $code ]] || fail "the exit code $code passes through"
done

server
printf 'one\ntwo' > "$work/sent"
KIND="$work/kind" ECHO_INPUT=1 bash "$work/auditus-owner" --move-export < "$work/sent" | cat > "$work/received"
[[ "$(cat "$work/kind")" == pipe:* ]] && cmp -s "$work/sent" "$work/received" \
  || fail "standard input and output are handed over as they are"

server
: > "$work/etc/auditus/restore-pending"
run --move-begin
nothing_ran 1 "no move begins while a restore is unfinished"
run --move-state
[[ $status -eq 0 && -e "$CALL" ]] || fail "the state can be asked while a restore is unfinished"

# kept <answer> <exit code> <case>: a way back after which the marker file must still be there
kept() {
  server
  echo "$number" > "$marker"
  ANSWER="$1" ANSWER_EXIT="$2" run --move-back --confirm
  [[ $status -ne 0 && -f "$marker" ]] || fail "$3"
}

kept '' 0 "exit 0 without the word deletes nothing"
kept 'moved-back=done\n' 1 "the word with another exit code deletes nothing"
kept 'moved-back=done\nsomething after it\n' 0 "the word must be the last line"
kept 'refused\n' 7 "a refusal deletes nothing"
[[ $status -eq 7 ]] || fail "a refusal keeps its exit code"

server
echo "$number" > "$marker"
ANSWER='now restart\nmoved-back=done\n' run --move-back --confirm
[[ $status -eq 0 && ! -e "$marker" && "$output" == *"now restart"* && "${output##*$'\n'}" == "moved-back=done" ]] \
  || fail "the word with exit 0 deletes the marker file"

server
ln -s "$work/gone" "$marker" 2>/dev/null || true
if [[ -L "$marker" ]]; then
  ANSWER='moved-back=done\n' run --move-back --confirm
  [[ $status -eq 0 && ! -L "$marker" ]] || fail "a marker file that is a dead link is deleted too"
elif [[ "$(uname -s)" == Linux ]]; then
  fail "no link can be created"
else
  echo "skipped: a marker file that is a dead link (no link can be created here)"
fi

server
mkdir "$marker"
ANSWER='moved-back=done\n' run --move-back --confirm
[[ $status -eq 1 && "$output" == *"again"* && "${output##*$'\n'}" != "moved-back=done" ]] \
  || fail "a marker that cannot be deleted is an error that asks for another call"

server
echo "$number" > "$marker"
ANSWER_EXIT=2 ANSWER='what is lost\n' run --move-back
[[ $status -eq 2 && -f "$marker" && "$output" == *"what is lost"* ]] || fail "without --confirm nothing is deleted"

server
echo "$number" > "$marker"
status=0
output="$(bash "$work/without-terminal" --move-back --confirm 2>&1 < /dev/null)" || status=$?
nothing_ran 2 "without a terminal the way back does not run"
[[ -f "$marker" ]] || fail "without a terminal nothing is deleted"

server
echo "$number" > "$marker"
GATE="$work/gate" ANSWER='moved-back=done\n' bash "$work/auditus-owner" --move-back --confirm > "$work/holder.log" 2>&1 &
holder=$!
for _ in $(seq 100); do
  [[ ! -s "$CALL" ]] || break
  sleep 0.1
done
[[ -s "$CALL" ]] || fail "the way back reaches its command"
rm "$CALL"
run --move-back --confirm
nothing_ran 1 "a second way back refuses while the first one runs"
kill -s TERM "$holder"
status=0
wait "$holder" || status=$?
holder=""
[[ $status -ne 0 && -f "$marker" ]] || fail "a way back stopped before the word deletes nothing"

server
echo "$number" > "$marker"
printf 'one\ntwo\n' > "$work/sent"
status=0
output="$(ECHO_INPUT=1 ANSWER='moved-back=done\n' bash "$work/auditus-owner" --move-back --confirm < "$work/sent" 2>&1)" || status=$?
[[ $status -eq 0 && "$output" == "$(cat "$work/sent")"$'\n'"moved-back=done" ]] || fail "standard input reaches the way back"

server
echo "$number" > "$marker"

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
  interrupted "$signal" "$code" "$work/auditus-owner" --move-back --confirm
  unit="$(sed -n 's/^--unit=//p' "$CALL")"
  [[ $status -eq $code && "$unit" == kc-command-auditus-*.service && "$(cat "$STOPPED")" == "$unit" && ! -e "$ACTIVE" ]] \
    || fail "$signal stops the own unit, after its start condition is gone, and ends with $code"
  [[ "$output" == *"aborted"* && "$output" == *"is open"* && "$output" != *"othing was changed"* ]] \
    || fail "$signal: the text says that the outcome is open"
  compgen -G "$work/auditus-command.*" > /dev/null && fail "$signal: the temporary folder is gone"
  [[ -f "$marker" ]] || fail "$signal: the marker file stays"
done
STOP_FAILS=1 interrupted TERM 143 "$work/auditus-owner" --move-back --confirm
[[ $status -eq 143 && "$output" == *"could not be stopped"* && "$output" == *"systemctl stop kc-command-auditus-"* ]] \
  || fail "a command that cannot be stopped is named"
rm -f "$ACTIVE"

# piped <input> <arguments>: like run, with a pipe on standard input
piped() {
  local input="$1"
  shift
  status=0
  output="$(printf '%s\n' "$input" | bash "$work/auditus-owner" "$@" 2>&1)" || status=$?
}
passed_on() { # <case> <argument>...: the program got exactly these arguments, after its own path
  local case_name="$1"
  shift
  [[ $status -eq 0 && "$(tail -n "$#" "$CALL")" == "$(printf '%s\n' "$@")" ]] || fail "$case_name"
}

server
for arguments in "--link-to-house code" "--forget-same-server now" "--disconnect-all-apps all" "--pair-offer auditus" \
  "--pair-offer auditus --origin https://a.example.org" "--withdraw-pairing" "--emergency-link --to-file" \
  "--emergency-link revoke-all now" "--app-token" "--app-token issue" "--app-token revoke-all" "--app-token issue ratio --unmasked" \
  "--app-token renew ratio --again" "--app-token issue Ratio" "--app-token status ratio now"; do
  piped code $arguments
  nothing_ran 2 "'$arguments' is not passed on"
done

# group <word> <arguments>: the group of the command runs only for a release that lists its own word
group() {
  local word="$1"
  shift
  server
  printf 'RELEASE_COMMANDS=%s\n' "$(echo "owner-mark pairing connections emergency-link owner-handover" | sed "s/ $word//")" \
    > "$work/opt/auditus/current/deploy/app.conf"
  piped code "$@"
  nothing_ran 1 "$1 needs the word $word"
}
for arguments in --link-to-house --forget-same-server --disconnect-all-apps "--pair-offer auditus --return-origin https://a.example.org" \
  "--withdraw-pairing $number"; do
  group pairing $arguments
done
for arguments in "issue ratio" "issue ratio --again" "renew ratio" "deny ratio" "status ratio"; do
  group connections --app-token $arguments
done
group emergency-link --emergency-link
group emergency-link --emergency-link revoke-all

server
ANSWER='link-to-house=done\n' ECHO_INPUT=1 piped 'the-code' --link-to-house
[[ $status -eq 0 && "$output" == "the-code"$'\n'"link-to-house=done" ]] || fail "the code arrives on standard input and the word counts"
[[ "$(tail -n 1 "$CALL")" == --link-to-house ]] || fail "the program gets the switch"
grep -q 'the-code' "$CALL" && fail "the code is in no argument"

ANSWER='' piped code --link-to-house
[[ $status -eq 1 ]] || fail "exit 0 without the word is no pairing"
ANSWER='link-to-house=done\n' ANSWER_EXIT=7 piped code --link-to-house
[[ $status -eq 7 ]] || fail "the word with another exit code is no pairing"

server
status=0
output="$(bash "$work/auditus-owner" --link-to-house 2>&1 < /dev/null)" || status=$?
nothing_ran 2 "the code comes through a pipe only"

server
: > "$work/etc/auditus/restore-pending"
piped code --link-to-house
nothing_ran 1 "nothing is paired while a restore is unfinished"
run --pair-offer auditus --return-origin https://a.example.org
nothing_ran 1 "nothing is offered while a restore is unfinished"

for verb in issue renew; do
  run --app-token "$verb" ratio
  nothing_ran 1 "no $verb while a restore is unfinished"
done
run --app-token deny ratio
passed_on "a no is taken while a restore is unfinished" --app-token deny ratio

# <app>-connect of the other app holds the lock of the Auditus server scripts itself.
server
mkdir -p "$work/run/kc"
exec 8>"$work/run/kc/auditus.lock"
flock -n 8 || fail "the lock is free"
run --app-token issue ratio --again
passed_on "a token is issued under the caller's lock" --app-token issue ratio --again
exec 8>&-

server
run --forget-same-server
passed_on "forgetting passes on" --forget-same-server
run --pair-offer auditus --return-origin https://a.example.org
passed_on "an offer passes on" --pair-offer auditus --return-origin https://a.example.org
run --emergency-link
passed_on "an emergency link passes on" --emergency-link
run --emergency-link revoke-all
passed_on "revoking passes on" --emergency-link revoke-all

server
status=0
output="$(bash "$work/without-terminal" --emergency-link 2>&1 < /dev/null)" || status=$?
nothing_ran 2 "a link is made on a terminal only"
status=0
output="$(bash "$work/without-terminal" --emergency-link revoke-all 2>&1 < /dev/null)" || status=$?
[[ $status -eq 0 ]] || fail "revoking needs no terminal"

server
run --move-state
grep -q 'BindReadOnlyPaths' "$CALL" && fail "without a hosts file of its own nothing is bound"
: > "$work/etc/auditus/hosts"
run --move-state --ask-house
grep -qx -- "--property=BindReadOnlyPaths=$work/etc/auditus/hosts:/etc/hosts" "$CALL" || fail "the command unit sees the hosts file of Auditus"

# Against the app.conf that ships with the release: every word of a root command has its commands here, and no command has another word.
declare -A commands=(
  [pairing]="--disconnect-all-apps --forget-same-server --link-to-house --pair-offer --withdraw-pairing"
  [connections]="--app-token"
  [emergency-link]="--emergency-link"
  [owner-handover]="--move-abort --move-back --move-begin --move-commit --move-export --move-state"
)
app_conf="$(dirname "$script")/app.conf"
listed=" $(sed -n 's/\r$//; s/^RELEASE_COMMANDS=//p' "$app_conf") "
for word in "${!commands[@]}"; do
  [[ "$listed" == *" $word "* ]] || fail "app.conf does not list $word"
  forwarded="$(sed '/^  --app-token)$/{N;N;N;s/\n */ /g}' "$script" | grep -E "^  --[a-z|-]+\).*release_word=\"$word\"" | sed 's/^ *//; s/).*//' | tr '|' '\n' | sort | paste -sd ' ')"
  [[ "$forwarded" == "${commands[$word]}" ]] || fail "$word forwards '$forwarded'"
  for switch in ${commands[$word]}; do
    case "$switch" in
      --pair-offer) arguments=("$switch" auditus --return-origin https://a.example.org) ;;
      --app-token) arguments=("$switch" status ratio) ;;
      --withdraw-pairing|--move-commit|--move-abort) arguments=("$switch" "$number") ;;
      *) arguments=("$switch") ;;
    esac
    server
    cp "$app_conf" "$work/opt/auditus/current/deploy/app.conf"
    ANSWER='link-to-house=done\n' piped code "${arguments[@]}"
    passed_on "$switch passes on for the shipped app.conf" "${arguments[@]}"
  done
done
[[ "$(grep -o 'release_word="[a-z-]*"' "$script" | sed 's/.*="//; s/"$//' | sort -u | paste -sd ' ')" == "connections emergency-link owner-handover pairing" ]] \
  || fail "the script knows a release word this test does not"

# Every call of auditus-owner that install-release.sh makes or tells root to make is one this script passes on.
calls="$(grep -oE '(auditus-owner|"\$move_command")( --[a-z-]+)+' "$(dirname "$script")/install-release.sh" | sed -E 's/^[^ ]+ //' | sort -u)"
for expected in --move-state --disconnect-all-apps "--move-back --confirm"; do
  grep -qxF -- "$expected" <<< "$calls" || fail "the calls of install-release.sh are not found ($expected)"
done
while IFS= read -r call; do
  server
  # Done by the script itself; tested below.
  [[ "$call" != "--forget-shared-ai"* ]] || continue
  # shellcheck disable=SC2086
  run $call
  [[ -e "$CALL" ]] || fail "install-release.sh names '$call', which auditus-owner does not pass on"
done <<< "$calls"

# The choice of another app's model is removed in the database itself, only with --confirm.
stub runuser 'printf "%s\n" "$@" > "$CALL"
echo "${REMOVED-1}"'
server
run --forget-shared-ai
nothing_ran 2 "without --confirm the choice stays"
[[ "$output" == *"own providers"*"--confirm"* ]] || fail "without --confirm the consequence is said"
server
run --forget-shared-ai --yes
nothing_ran 2 "another word does not confirm"
server
run --forget-shared-ai --confirm
[[ $status -eq 0 && "$output" == *"own providers"* ]] && grep -q "DELETE FROM public.shared_ai_selection" "$CALL" \
  || fail "with --confirm the choice is removed and the own providers are named"
server
REMOVED=0 run --forget-shared-ai --confirm
[[ $status -eq 0 && "$output" == *"nothing was changed"* ]] || fail "without a choice nothing is changed"
server
REMOVED=ERROR run --forget-shared-ai --confirm
[[ $status -eq 1 ]] || fail "a database that gives no number is a failure"

echo "ok: auditus-owner"

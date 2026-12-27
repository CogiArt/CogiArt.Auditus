#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# The whole restore against a real PostgreSQL and systemd: it lays out an installation of a published API as server-setup.sh does
# (users, folders, database with peer sign-in, settings, key ring certificate, auditus-api.service), sets up the owner over the unix
# socket, takes a backup with backup.sh, changes something and runs auditus-restore. First with a backup that is newer than the
# program, then with the command terminated by SIGTERM and then with the script itself interrupted by SIGINT, which all have to leave everything as it was before the run; then with the good one, which has to bring the backup's state back
# with every access ended. It creates the user auditus, /etc/auditus, /var/lib/auditus, /opt/auditus, /srv/auditus and the database
# auditus and does not remove them, so it refuses to run where one of them exists. For a throwaway CI runner only, never for a server.
# Needs: systemd, a running PostgreSQL with peer sign-in over the local socket, age, curl, openssl, oathtool, python3, dotnet.
#
# Usage (as root): DOTNET=<dotnet> auditus-restore-server.sh <published API folder>

set -euo pipefail

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
[[ $# -eq 1 && -f "$1/CogiArt.Auditus.Api.dll" ]] || { echo "Usage: auditus-restore-server.sh <published API folder>" >&2; exit 2; }
here="$(cd "$(dirname "$0")/.." && pwd)"

superuser() { (cd / && runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -tAq -d postgres -c "$1"); }
# sql <statement> [database]
sql() { (cd / && runuser -u auditus -- psql -h /var/run/postgresql -X -v ON_ERROR_STOP=1 -tAq -d "${2:-auditus}" -c "$1"); }

if id auditus >/dev/null 2>&1 || [[ -e /etc/auditus || -e /var/lib/auditus || -e /opt/auditus || -e /srv/auditus ]] \
  || [[ -n "$(superuser "SELECT 1 FROM pg_database WHERE datname = 'auditus'")" ]]; then
  echo "This machine has an Auditus user, folder or database; this test does not run here." >&2
  exit 1
fi

readonly host="auditus.example.org"
readonly password="restore-server-password-7b2e"
readonly marker="/etc/auditus/restore-pending"
readonly newer_migration="99990101000000_NewerThanTheProgram"
work="$(mktemp -d)"

fail() {
  echo "FAIL: $1" >&2
  journalctl -u auditus-api -n 40 --no-pager >&2 || true
  exit 1
}

# /usr/bin/dotnet, as on the server; a runner may keep the runtime elsewhere.
dotnet_usable() {
  [[ -x /usr/bin/dotnet ]] && ( cd / && runuser -u nobody -- /usr/bin/dotnet --list-runtimes 2>/dev/null ) \
    | grep '^Microsoft\.AspNetCore\.App 10\.' >/dev/null
}
if ! dotnet_usable; then
  [[ ! -e /usr/bin/dotnet && ! -L /usr/bin/dotnet ]] || mv /usr/bin/dotnet /usr/bin/dotnet.before-auditus-restore
  ln -s "$(readlink -f "${DOTNET:?}")" /usr/bin/dotnet
  dotnet_usable || fail "no ASP.NET Core 10 runtime at /usr/bin/dotnet"
fi

useradd --system --user-group --home-dir /var/lib/auditus --shell /usr/sbin/nologin auditus
groupadd --system --force auditus-proxy
install -d -o root -g root -m 0755 /opt/auditus /opt/auditus/releases /opt/auditus/releases/probe /etc/auditus /srv/auditus
install -d -o auditus -g auditus -m 0700 /var/lib/auditus
cp -r "$1" /opt/auditus/releases/probe/api
printf 'keyring-check 1\nafter-restore 1\n' > /opt/auditus/releases/probe/RELEASE
: > /opt/auditus/releases/probe/release.env
chmod -R a+rX,go-w /opt/auditus/releases/probe
ln -s /opt/auditus/releases/probe /opt/auditus/current

superuser "CREATE ROLE auditus LOGIN"
superuser "CREATE DATABASE auditus OWNER auditus ENCODING 'UTF8' TEMPLATE template0"
superuser "REVOKE CONNECT ON DATABASE auditus FROM PUBLIC"

printf '%s\n' \
  "Auditus__Deployment__Mode=Internet" \
  "Auditus__Deployment__PublicOrigin=https://$host" \
  "Security__KeyRingPath=/var/lib/auditus/keyring" \
  "ConnectionStrings__Default=Host=/var/run/postgresql;Database=auditus;Username=auditus" \
  "Auditus__Speech__LocalSttUrl=http://127.0.0.1:9/" \
  "Auditus__PollingEnabled=false" \
  "Helpers__SupervisorEnabled=false" \
  "Helpers__DataPath=/var/lib/auditus/helpers" \
  "Auditus__TimeZoneId=Europe/Zurich" > /etc/auditus/auditus.env
bash "$here/create-keyring-certificate.sh" >/dev/null
chown root:auditus /etc/auditus/auditus.env
chmod 0640 /etc/auditus/auditus.env

age-keygen -o "$work/identity" 2>/dev/null
age-keygen -y "$work/identity" > /etc/auditus/backup-recipient.txt
chmod 0644 /etc/auditus/backup-recipient.txt

install -m 0644 "$here/systemd/auditus-api.service" /etc/systemd/system/
systemctl daemon-reload
install -m 0755 "$here/backup.sh" /usr/local/sbin/auditus-backup

api() {
  curl -sS --unix-socket /run/auditus/api.sock -H "Host: $host" -H "X-Forwarded-Proto: https" -H "X-Forwarded-For: 198.51.100.7" \
    -H "Sec-Fetch-Site: same-origin" -H "X-Auditus-Request: 1" -H "Content-Type: application/json" "$@"
}
field() { python3 -c 'import json, sys; print(json.load(sys.stdin)[sys.argv[1]])' "$1"; }
healthy() {
  for _ in $(seq 90); do
    if api -f -o /dev/null http://auditus/api/session 2>/dev/null; then return 0; fi
    sleep 1
  done
  return 1
}
state() { api -H "Cookie: $cookie" http://auditus/api/session | field state; }
count() { sql "SELECT count(*) FROM $1" "${2:-auditus}"; }
token() { # <label> <hash digit>
  sql "INSERT INTO mcp_access_token (id, owner_id, label, token_hash, display_suffix, created_utc, expires_utc)
       VALUES (gen_random_uuid(), 1, '$1', repeat('$2', 64), 'abcd', now(), now() + interval '30 days')"
}

# backup <name>: what backup.sh writes, moved to <work>/<name>.dump.age and <name>.keyring.tar.age
backup() {
  bash "$here/backup.sh" nightly >/dev/null
  mv /srv/auditus/backups/auditus-nightly-*.dump.age "$work/$1.dump.age"
  mv /srv/auditus/backups/auditus-nightly-*.keyring.tar.age "$work/$1.keyring.tar.age"
}

# restore <backup name>; sets status
restore() {
  cp "$work/identity" "$work/identity.$1"
  status=0
  bash "$here/auditus-restore" "$work/$1.dump.age" "$work/$1.keyring.tar.age" "$work/identity.$1" || status=$?
}

systemctl start auditus-api
healthy || fail "the API does not start"
code="$(cat /var/lib/auditus/setup-code.txt)"
enrolment="$(api -X POST -d "{\"setupCode\":\"$code\"}" http://auditus/api/session/setup/authenticator)"
secret="$(field secret <<<"$enrolment")"
enrolment_id="$(field enrolmentId <<<"$enrolment")"
cookie="$(api -D - -o /dev/null -X POST \
  -d "{\"password\":\"$password\",\"setupCode\":\"$code\",\"enrolmentId\":\"$enrolment_id\",\"totpCode\":\"$(oathtool -b --totp "$secret")\"}" \
  http://auditus/api/session/setup | sed -n 's/^[Ss]et-[Cc]ookie: \(__Host-auditus_session=[^;]*\).*/\1/p' | head -n1)"
[[ -n "$cookie" && "$(state)" == "SignedIn" ]] || fail "the setup gave no session"

token before-backup a
sql "INSERT INTO vault_device (id, name, origin, token_hash, created_utc)
     VALUES (gen_random_uuid(), 'probe', 'chrome-extension://' || repeat('a', 32), repeat('d', 64), now())"
sql "INSERT INTO app_link_client (id, label, state, token_hash, protected_link_key, allowed_sections, created_utc)
     VALUES (gen_random_uuid(), 'probe', 'Active', repeat('b', 64), 'x', 'ai-providers', now())"

backup good
sql "INSERT INTO \"__EFMigrationsHistory\" (migration_id, product_version) VALUES ('$newer_migration', '10.0.0')"
sleep 1
backup newer
sql "DELETE FROM \"__EFMigrationsHistory\" WHERE migration_id = '$newer_migration'"
token after-backup c

echo "== a backup newer than the program"
restore newer
[[ $status -ne 0 ]] || fail "a backup newer than the program was accepted"
[[ ! -e "$marker" ]] || fail "the marker stayed after the swap back"
healthy || fail "the API does not run after the swap back"
[[ "$(state)" == "SignedIn" ]] || fail "the session from before the failed run is gone"
[[ "$(count "mcp_access_token WHERE revoked_utc IS NULL")" == 2 ]] || fail "the database is not the one from before the failed run"

# Waits until the run has swapped the databases, then holds the owner row of the restored one, where the command ends the access.
hold_the_command() {
  (
    for _ in $(seq 600); do
      [[ -z "$(superuser "SELECT 1 FROM pg_database WHERE datname ~ '^auditus_before_'")" ]] || break
      sleep 0.2
    done
    cd / && runuser -u postgres -- psql -X -q -d auditus -c "BEGIN; SELECT 1 FROM owner_account FOR UPDATE; SELECT pg_sleep(120); COMMIT;"
  ) >/dev/null 2>&1 &
}
command_is_held() {
  for _ in $(seq 600); do
    [[ -z "$(superuser "SELECT 1 FROM pg_stat_activity WHERE datname = 'auditus' AND wait_event_type = 'Lock'")" ]] || return 0
    sleep 0.2
  done
  return 1
}
# As before the run: no marker, the command's unit gone, the API running on the old database.
unchanged() {
  [[ ! -e "$marker" ]] || fail "the marker stayed after the swap back"
  ! systemctl is-active --quiet auditus-restore-command.service || fail "the command still runs"
  healthy || fail "the API does not run after the swap back"
  [[ "$(state)" == "SignedIn" && "$(count "mcp_access_token WHERE revoked_utc IS NULL")" == 2 ]] \
    || fail "the state from before the $1 run is not back"
}

echo "== the command ended by SIGTERM"
hold_the_command
(
  command_is_held && pkill -TERM -f '^/usr/bin/dotnet .*--after-restore --confirm' && touch "$work/terminated"
) &
sleep 1
restore good
wait
[[ -e "$work/terminated" ]] || fail "the command was not terminated while it ran"
[[ $status -ne 0 ]] || fail "a terminated command counted as success"
unchanged terminated

echo "== the script interrupted by SIGINT"
hold_the_command
cp "$work/identity" "$work/identity.interrupted"
sleep 1
# A background job of a script ignores SIGINT unless it gets the default back.
env --default-signal=INT bash "$here/auditus-restore" "$work/good.dump.age" "$work/good.keyring.tar.age" "$work/identity.interrupted" &
script=$!
command_is_held || fail "the command did not reach the lock"
kill -INT "$script"
status=0
wait "$script" || status=$?
[[ $status -ne 0 ]] || fail "an interrupted run counted as success"
unchanged interrupted
wait

echo "== the server lock and the command's condition"
(
  exec 9>/run/kc/auditus.lock
  flock -n 9 || exit 1
  status=0
  answer="$(env -u KC_LOCK_HELD bash "$here/backup.sh" nightly 2>&1 9>&-)" || status=$?
  [[ $status -ne 0 && "$answer" == *"No backup was written."* ]]
) || fail "a backup ran while another script held the lock"
[[ -z "$(systemd-run --quiet --wait --pipe --collect --property=ConditionPathExists="$work/not-there" /bin/echo ran)" ]] \
  || fail "a command unit ran although its condition does not hold"

echo "== the good backup"
sleep 1
restore good
[[ $status -eq 0 ]] || fail "the restore failed"
[[ ! -e "$marker" && ! -e "$work/identity.good" ]] || fail "marker or identity file left behind"
healthy || fail "the API does not run after the restore"
[[ "$(state)" != "SignedIn" ]] || fail "the sign-in from before the backup still counts"
[[ "$(count "mcp_access_token WHERE label = 'after-backup'")" == 0 && "$(count "mcp_access_token WHERE label <> 'Ratio'")" == 1 ]] \
  || fail "the database is not the one of the backup"
[[ "$(count "mcp_access_token WHERE label = 'Ratio'")" == 1 ]] || fail "the no for Ratio does not stand after the restore"
[[ "$(count "mcp_access_token WHERE revoked_utc IS NULL")" == 0 ]] || fail "a token of an AI tool still counts"
[[ "$(count "vault_device WHERE revoked_utc IS NULL")" == 0 ]] || fail "an extension device still counts"
[[ "$(count "app_link_client WHERE state <> 'Revoked'")" == 0 ]] || fail "a connected app still counts"
kept="$(superuser "SELECT max(datname) FROM pg_database WHERE datname ~ '^auditus_before_'")"
[[ -n "$kept" && "$(count "mcp_access_token WHERE label = 'after-backup'" "$kept")" == 1 ]] || fail "the old database was not kept"
[[ -n "$(find /var/lib/auditus -maxdepth 1 -name 'keyring.before-*')" ]] || fail "the old key ring was not kept"
[[ -n "$(find /srv/auditus/backups -name 'auditus-pre-deploy-*.dump.age')" ]] || fail "no backup of the state before the restore"
sleep 31
answer="$(api -o /dev/null -w '%{http_code}' -X POST \
  -d "{\"password\":\"$password\",\"totpCode\":\"$(oathtool -b --totp "$secret")\"}" http://auditus/api/session/login)"
[[ "$answer" == "204" ]] || fail "sign-in with password and code after the restore answers $answer"

systemctl stop auditus-api
echo "ok: auditus-restore on a server"

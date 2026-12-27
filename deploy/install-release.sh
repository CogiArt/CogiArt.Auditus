#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Installs one release on the Auditus server (installed as /usr/local/sbin/auditus-install-release, run as root by deploy/deploy.ps1):
# checks the archive against its .sha256 (a failed check removes the unpacked folder again), writes an encrypted dump first (auditus-backup pre-deploy), unpacks into
# /opt/auditus/releases/<version> (root-owned, read-only for the services), writes release.env (path and SHA-256 of the WhatsApp
# helper and, when RELEASE names it, of the Signal helper auditus-sm; Auditus checks them before it starts a helper), switches the symlink /opt/auditus/current in one rename, restarts
# auditus-stt and auditus-api and checks both (Stt on 127.0.0.1, the API on its unix socket as the user caddy, so a socket Caddy
# cannot open fails the check, with the public Host header). Before the switch a release that brings the key ring check (a line
# "keyring-check" in RELEASE) is asked with the service's user and environment whether it can use the key ring (read-only file
# system, no new privileges, at most 60 seconds). It goes on with "yes", and with "empty" (no key yet) only when "current" does not
# exist, not even as a link; anything else, also a check without an answer, stops the install, removes the unpacked folder and leaves
# the running version untouched. A failed
# check switches back to the previous release and restarts it; on a first installation there is none, so the new one stays and the script
# says so. While the first setup is open (the setup code file exists), the end of a
# successful install shows the setup link (auditus-setup-link); with AUDITUS_HIDE_SETUP_LINK=1 (deploy.ps1 -HideSetupLink) it only
# names the command. It holds the lock of the Auditus server scripts (/run/kc/auditus.lock): while another of them runs it refuses
# at once and changes nothing. Then it stops commands of Auditus that an interrupted script left behind.
# While /etc/auditus/sign-in-at-house exists it switches (also with --rollback) only to a release whose
# deploy/app.conf lists owner-mark in RELEASE_COMMANDS. A release that knows derived sessions (opened by a sign-in at another app or with an emergency link)
# says so with a line "derived-sessions" in RELEASE. Before every switch from such a release to one without that line (--rollback, the
# switch back after a failed check, an older archive) it stops auditus-api and ends the derived sessions in the database, because the
# other release would take them for ordinary ones. When that fails nothing is switched and auditus-api stays stopped.
# A release that limits a token issued for another app and a connection paired by root on this server says so with a line "app-access" in
# RELEASE. While such a token or connection is valid, no switch goes to a release without that line, also not back after a failed check.
# A release that knows an AI model taken over from another app says so with a line "shared-ai" in RELEASE. While such a choice is stored,
# no switch goes to a release without that line, which would answer with the own providers instead.
# When the running release lists owner-handover there, it is asked first whether the
# sign-in is being moved to another app (auditus-owner --move-state): while it is, nothing is installed or rolled back; without a clear
# answer only a release that lists owner-handover too is switched to. After the move a release without owner-handover may still be switched
# to; the script then warns that the sign-in cannot be taken back there. A release from before the unix socket does not start with the settings
# of a later one (systemd unit, auditus.env, Caddyfile); switching back across that change needs those files restored first. The three newest releases are kept for a manual rollback (auditus-install-release --rollback).
#
# Usage (as root): auditus-install-release <archive.tar.gz> | --rollback

set -euo pipefail
umask 022

readonly releases="/opt/auditus/releases"
readonly current="/opt/auditus/current"
readonly keep=3
readonly api_socket="/run/auditus/api.sock"
readonly api_health="http://auditus/api/session"
readonly stt_health="http://127.0.0.1:5095/health"
readonly health_attempts=60
readonly default_setup_code_file="/var/lib/auditus/setup-code.txt"
readonly setup_link="/usr/local/sbin/auditus-setup-link"
readonly sign_in_marker="/etc/auditus/sign-in-at-house"
readonly sign_in_word="owner-mark"
readonly derived_sessions_line="derived-sessions"
readonly app_access_line="app-access"
readonly shared_ai_line="shared-ai"
readonly move_word="owner-handover"
readonly move_command="/usr/local/sbin/auditus-owner"
readonly run_command="/usr/local/lib/auditus/run-command.sh"

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }

# One server script of Auditus changes the server at a time. The lock file is never removed; the lock ends with the process. A script
# that calls another one passes KC_LOCK_HELD on, so the lock is not taken twice. A child that keeps running must be started with 9>&-.
take_server_lock() {
  [[ "${KC_LOCK_HELD:-}" != "auditus" ]] || return 0
  # A folder of root's own: a user who could open the lock file could hold the lock.
  install -d -m 0700 /run/kc
  exec 9>/run/kc/auditus.lock
  flock -n 9 || { echo "Another Auditus server script is running (lock /run/kc/auditus.lock); nothing was changed. Try again when it has finished." >&2; exit 1; }
  export KC_LOCK_HELD=auditus
}

take_server_lock

if [[ -e /etc/auditus/restore-pending || -L /etc/auditus/restore-pending ]]; then
  echo "A restore is not finished (/etc/auditus/restore-pending); run auditus-restore again first. Nothing was changed." >&2
  exit 1
fi

# A command that an interrupted script left behind must not work on the database beside a backup or a switch.
systemctl stop "kc-command-auditus-*.service" \
  || { echo "A command of Auditus could not be stopped; nothing was changed. See: systemctl list-units --all 'kc-command-auditus-*'" >&2; exit 1; }

public_host="$(sed -n 's|^Auditus__Deployment__PublicOrigin=https://||p' /etc/auditus/auditus.env | cut -d/ -f1 | cut -d: -f1)"
[[ -n "$public_host" ]] || { echo "No public origin in /etc/auditus/auditus.env." >&2; exit 1; }
setup_code_file="$(sed -n 's|^Auditus__Deployment__SetupCodePath=||p' /etc/auditus/auditus.env | tail -n1 | tr -d '\r')"
setup_code_file="${setup_code_file:-$default_setup_code_file}"

switch_to() {
  ln -sfn "$1" "$current.next"
  mv -T "$current.next" "$current"
}

healthy() {
  for _ in $(seq "$health_attempts"); do
    if curl -fs -o /dev/null --max-time 3 "$stt_health" \
       && runuser -u caddy -- curl -fs -o /dev/null --max-time 3 --unix-socket "$api_socket" -H "Host: $public_host" "$api_health"; then
      return 0
    fi
    sleep 2
  done
  return 1
}

# The shared server scripts stop units of this name before they change anything, so a command left behind does not go on beside them.
key_ring_answer() {
  systemd-run --quiet --wait --pipe --collect --uid=auditus --gid=auditus \
    --unit="kc-command-auditus-$$-$RANDOM" \
    --property=UMask=0077 \
    --property=Type=oneshot \
    --property=TimeoutStartSec=60 \
    --property=TimeoutStopSec=10 \
    --property=NoNewPrivileges=yes \
    --property=ProtectSystem=strict \
    --property=PrivateTmp=yes \
    --property=EnvironmentFile=/etc/auditus/auditus.env \
    --property=EnvironmentFile="$1/release.env" \
    --property=WorkingDirectory="$1/api" \
    --setenv=ASPNETCORE_ENVIRONMENT=Production \
    --setenv=HOME=/var/lib/auditus \
    --setenv=DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    /bin/bash "$run_command" /usr/bin/dotnet "$1/api/CogiArt.Auditus.Api.dll" --check-key-ring
}

restart_services() {
  systemctl restart auditus-stt
  systemctl restart auditus-api
}

# lists_word <release folder> <word>: whether its deploy/app.conf has the word in RELEASE_COMMANDS
lists_word() {
  local word
  for word in $(sed -n 's/\r$//; s/^RELEASE_COMMANDS=//p' "$1/deploy/app.conf" 2>/dev/null); do
    [[ "$word" != "$2" ]] || return 0
  done
  return 1
}

# While the marker file exists (a dead link counts), only a release whose deploy/app.conf lists the word may be switched to.
marker_exists() { [[ -e "$sign_in_marker" || -L "$sign_in_marker" ]]; }
knows_sign_in_marker() {
  marker_exists || return 0
  lists_word "$1" "$sign_in_word"
}

# Asks the running release whether the sign-in is being moved; ends the script while it is. Sets moved when another app handles the sign-in
# and move_unclear when there is no answer.
move_unclear=""
moved=""
refuse_during_move() {
  [[ -n "$previous" ]] && lists_word "$previous" "$move_word" || return 0
  local answer state status=0
  answer="$("$move_command" --move-state < /dev/null)" || status=$?
  state="$(sed -n 's/^state=//p' <<< "$answer")"
  if [[ "$state" == "running" ]]; then
    echo "The sign-in of this server is being moved to another app; nothing was changed. Run the script that moves it again to finish, or take the sign-in back at a terminal: auditus-owner --move-back --confirm" >&2
    exit 1
  fi
  [[ $status -eq 0 && ( "$state" == "none" || "$state" == "moved" ) ]] || move_unclear=1
  [[ "$state" != "moved" ]] || moved=1
}

# warn_without_way_back <release folder>: after the move a release that does not know it is allowed, but it cannot take the sign-in back
warn_without_way_back() {
  [[ -n "$moved" ]] || marker_exists || return 0
  ! lists_word "$1" "$move_word" || return 0
  echo "WARNING: another app handles the sign-in of this server, and $(basename "$1") does not have the commands for that ($move_word is not in RELEASE_COMMANDS of its deploy/app.conf). With it you get in only with a passkey and, as far as that version can, through the other app; auditus-owner --move-back is missing there. To take the sign-in back, install a version that has it first." >&2
}

# allowed_without_answer <release folder>: a release that does not know a move could open the sign-in again
allowed_without_answer() {
  [[ -n "$move_unclear" ]] || return 0
  if lists_word "$1" "$move_word"; then
    echo "The running version gave no clear answer whether the sign-in is being moved; $(basename "$1") knows such a move, so it goes on." >&2
    return 0
  fi
  echo "The running version gave no clear answer whether the sign-in is being moved, and $(basename "$1") does not know such a move ($move_word is not in RELEASE_COMMANDS of its deploy/app.conf); nothing was switched, the running version stays." >&2
  exit 1
}

refuse_unmarked() {
  echo "Another app handles the sign-in of this server ($sign_in_marker exists) and $(basename "$1") does not know that ($sign_in_word is not in RELEASE_COMMANDS of its deploy/app.conf); nothing was switched, the running version stays. Use a newer version. Do not delete the file." >&2
  exit 1
}

knows_derived_sessions() { grep -q "^$derived_sessions_line " "$1/RELEASE" 2>/dev/null; }

# The numbers are the stored values of the sign-in methods of a derived session and of one opened with an emergency link. A database without the table or a column has none.
derived_sessions_sql() {
  cat <<'SQL'
DO $$
BEGIN
  IF (SELECT count(*) FROM pg_attribute
      WHERE attrelid = to_regclass('public.owner_session') AND attname IN ('auth_method', 'revoked_utc') AND NOT attisdropped) = 2 THEN
    UPDATE public.owner_session SET revoked_utc = now() WHERE auth_method IN (4, 5) AND revoked_utc IS NULL;
  END IF;
END
$$;
SQL
}

# Prints two numbers: the valid tokens issued for another app and the valid connections paired by root. A database without a table or a column has none.
app_access_sql() {
  cat <<'SQL'
DO $$
DECLARE
  tokens bigint := 0;
  connections bigint := 0;
BEGIN
  IF EXISTS (SELECT 1 FROM pg_attribute
      WHERE attrelid = to_regclass('public.mcp_access_token') AND attname = 'issued_for' AND NOT attisdropped) THEN
    SELECT count(*) INTO tokens FROM public.mcp_access_token
      WHERE issued_for IS NOT NULL AND revoked_utc IS NULL AND expires_utc > now();
  END IF;
  IF EXISTS (SELECT 1 FROM pg_attribute
      WHERE attrelid = to_regclass('public.app_link_client') AND attname = 'paired_by_root' AND NOT attisdropped) THEN
    SELECT count(*) INTO connections FROM public.app_link_client
      WHERE paired_by_root AND (state = 'Active' OR (state = 'Waiting' AND code_expires_utc > now()));
  END IF;
  PERFORM set_config('auditus.app_access', tokens || ' ' || connections, false);
END
$$;
SELECT current_setting('auditus.app_access');
SQL
}

# refuse_while_app_access <release folder> <what happened>: ends the script while access is valid that this release does not limit
refuse_while_app_access() {
  local count tokens connections
  ! grep -q "^$app_access_line " "$1/RELEASE" 2>/dev/null || return 0
  [[ -e "$current" || -L "$current" ]] || return 0
  if ! count="$(cd / && runuser -u postgres -- env PGOPTIONS='-c search_path=pg_catalog' \
      psql -X -v ON_ERROR_STOP=1 -tAq -d auditus -c "$(app_access_sql)")" || [[ ! "$count" =~ ^[0-9]+\ [0-9]+$ ]]; then
    echo "The database did not say whether other apps have access that $(basename "$1") does not limit; $2" >&2
    exit 1
  fi
  read -r tokens connections <<< "$count"
  if [[ "$count" != "0 0" ]]; then
    echo "Other apps on this server have valid access that $(basename "$1") does not limit to them and to this server; $2" >&2
    [[ "$tokens" == 0 ]] || echo "Access tokens issued for other apps: $tokens. End each with <app>-connect auditus --answer no, or sign in to Auditus and revoke it there." >&2
    [[ "$connections" == 0 ]] || echo "Apps connected on this server by root, and pairing codes: $connections. End them at a terminal: auditus-owner --disconnect-all-apps" >&2
    echo "Then run auditus-install-release again." >&2
    exit 1
  fi
}

# Prints the number of stored choices of another app's model. A database without the table has none.
shared_ai_sql() {
  cat <<'SQL'
DO $$
DECLARE
  choices bigint := 0;
BEGIN
  IF to_regclass('public.shared_ai_selection') IS NOT NULL THEN
    SELECT count(*) INTO choices FROM public.shared_ai_selection;
  END IF;
  PERFORM set_config('auditus.shared_ai', choices::text, false);
END
$$;
SELECT current_setting('auditus.shared_ai');
SQL
}

# refuse_while_shared_ai <release folder> <what happened>: ends the script while a choice is stored that this release does not know
refuse_while_shared_ai() {
  local count
  ! grep -q "^$shared_ai_line " "$1/RELEASE" 2>/dev/null || return 0
  [[ -e "$current" || -L "$current" ]] || return 0
  if ! count="$(cd / && runuser -u postgres -- env PGOPTIONS='-c search_path=pg_catalog' \
      psql -X -v ON_ERROR_STOP=1 -tAq -d auditus -c "$(shared_ai_sql)")" || [[ ! "$count" =~ ^[0-9]+$ ]]; then
    echo "The database did not say whether a model of another app is chosen, which $(basename "$1") does not know; $2" >&2
    exit 1
  fi
  if [[ "$count" != 0 ]]; then
    echo "A model of another app is chosen and $(basename "$1") does not know that; it would use the own providers instead; $2" >&2
    echo "First go back to the own providers in Auditus (AI settings). When that page cannot be reached, run auditus-owner --forget-shared-ai --confirm at a terminal; Auditus then uses its own providers. Then run auditus-install-release again." >&2
    exit 1
  fi
}

# Called before the link changes: a failure leaves the release in place that knows these sessions, and the next call tries again.
end_derived_sessions_before() {
  local left
  ! knows_derived_sessions "$1" || return 0
  [[ -e "$current" || -L "$current" ]] || return 0
  left="$(readlink -e "$current" || true)"
  # A release that cannot be read counts as one that knows them.
  if [[ -f "$left/RELEASE" ]] && ! knows_derived_sessions "$left"; then
    return 0
  fi
  if ! systemctl stop auditus-api; then
    echo "auditus-api does not stop; nothing was switched to $(basename "$1"). See journalctl -u auditus-api." >&2
    exit 1
  fi
  if ! (cd / && runuser -u postgres -- env PGOPTIONS='-c search_path=pg_catalog' \
      psql -X -v ON_ERROR_STOP=1 -q -d auditus -c "$(derived_sessions_sql)"); then
    echo "The derived sessions could not be ended in the database; nothing was switched to $(basename "$1") and auditus-api stays stopped. Repair the database, then run auditus-install-release again (--rollback for an installed release)." >&2
    exit 1
  fi
}

previous="$(readlink -e "$current" 2>/dev/null || true)"
refuse_during_move

if [[ "${1:-}" == "--rollback" ]]; then
  target="$(for folder in $(ls -1dt "$releases"/auditus-*); do if [[ "$folder" != "$previous" && -f "$folder/release.env" ]]; then echo "$folder"; break; fi; done)"
  [[ -n "$target" ]] || { echo "No other release to roll back to." >&2; exit 1; }
  knows_sign_in_marker "$target" || refuse_unmarked "$target"
  allowed_without_answer "$target"
  refuse_while_app_access "$target" "nothing was switched, the running version stays."
  refuse_while_shared_ai "$target" "nothing was switched, the running version stays."
  end_derived_sessions_before "$target"
  warn_without_way_back "$target"
  switch_to "$target"
  restart_services
  healthy || { echo "Rolled back to $(basename "$target"), but the health check fails." >&2; exit 1; }
  echo "Rolled back to $(basename "$target")."
  exit 0
fi

archive="${1:?archive}"
[[ -f "$archive" && -f "$archive.sha256" ]] || { echo "Archive or its .sha256 is missing." >&2; exit 1; }
( cd "$(dirname "$archive")" && sha256sum --check --quiet "$(basename "$archive").sha256" )
name="$(basename "$archive" .tar.gz)"
[[ "$name" =~ ^auditus-[0-9]{8}-[0-9]{6}-[0-9a-f]{10}$ ]] || { echo "Unexpected archive name $name." >&2; exit 1; }
target="$releases/$name"
[[ ! -e "$target" ]] || { echo "$name is installed already." >&2; exit 1; }
[[ -f "$run_command" ]] || { echo "$run_command is missing; nothing was changed. Install it from deploy/run-command.sh (docs/deployment.md)." >&2; exit 1; }
trap 'rm -rf -- "$target"' EXIT

if runuser -u postgres -- psql -tAqc "SELECT 1 FROM pg_database WHERE datname = 'auditus'" 2>/dev/null | grep -q 1; then
  /usr/local/sbin/auditus-backup pre-deploy
fi

tar -xzf "$archive" -C "$releases" --no-same-owner
chown -R root:root "$target"
chmod -R go-w "$target"
knows_sign_in_marker "$target" || refuse_unmarked "$target"
allowed_without_answer "$target"
refuse_while_app_access "$target" "nothing was switched, the running version stays."
refuse_while_shared_ai "$target" "nothing was switched, the running version stays."
helper_sha="$(awk '/^auditus-wa-sha256 /{print $2}' "$target/RELEASE")"
[[ "$(sha256sum "$target/helpers/auditus-wa" | cut -d' ' -f1)" == "$helper_sha" ]] || { echo "Helper hash differs from RELEASE." >&2; exit 1; }
sm_sha="$(awk '/^auditus-sm-sha256 /{print $2}' "$target/RELEASE")"
if [[ -n "$sm_sha" ]]; then
  [[ "$(sha256sum "$target/helpers/auditus-sm" | cut -d' ' -f1)" == "$sm_sha" ]] || { echo "Signal helper hash differs from RELEASE." >&2; exit 1; }
fi
{
  echo "Helpers__WhatsApp__Path=$target/helpers/auditus-wa"
  echo "Helpers__WhatsApp__Sha256=$helper_sha"
  if [[ -n "$sm_sha" ]]; then
    echo "Helpers__Signal__Path=$target/helpers/auditus-sm"
    echo "Helpers__Signal__Sha256=$sm_sha"
  fi
} > "$target/release.env"
chmod 0644 "$target/release.env"

if grep -q '^keyring-check ' "$target/RELEASE"; then
  status=0
  answer="$(key_ring_answer "$target")" || status=$?
  case "$answer:$status" in
    yes:0) ;;
    empty:2)
      [[ ! -e "$current" && ! -L "$current" ]] \
        || { echo "$name finds no key in the key ring although a release is installed; nothing was switched, the running version stays." >&2; exit 1; }
      ;;
    no:1)
      echo "$name cannot use the key ring; nothing was switched, the running version stays." >&2
      exit 1
      ;;
    *)
      echo "The key ring check of $name gave no answer (time limit, systemd-run or the program failed); nothing was switched, the running version stays." >&2
      exit 1
      ;;
  esac
fi

end_derived_sessions_before "$target"
warn_without_way_back "$target"
trap - EXIT
switch_to "$target"
restart_services
if ! healthy; then
  echo "Health check failed for $name." >&2
  # No marker check: this only returns to the release that was just running, and the marker file is only ever written by the handover
  # script, which first requires an installed release that carries owner-mark.
  if [[ -n "$previous" && -d "$previous" ]]; then
    refuse_while_app_access "$previous" "it is not switched back to, $name stays installed."
    refuse_while_shared_ai "$previous" "it is not switched back to, $name stays installed."
    end_derived_sessions_before "$previous"
    warn_without_way_back "$previous"
    switch_to "$previous"
    restart_services
    echo "Switched back to $(basename "$previous")." >&2
  else
    echo "There is no earlier version to switch back to; $name stays installed." >&2
  fi
  exit 1
fi

ls -1dt "$releases"/auditus-* | tail -n +"$((keep + 1))" | { grep -v -x "$target" || true; } | xargs -r rm -rf
rm -f "$archive" "$archive.sha256"
echo "Installed $name."
if [[ -f "$setup_code_file" && -x "$setup_link" ]]; then
  if [[ "${AUDITUS_HIDE_SETUP_LINK:-}" == "1" ]]; then
    echo "Auditus is ready for its first setup: run sudo auditus-setup-link on the server to show the setup link."
  else
    "$setup_link" || echo "The setup link could not be shown; run: sudo auditus-setup-link" >&2
  fi
fi

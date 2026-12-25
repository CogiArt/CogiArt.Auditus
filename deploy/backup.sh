#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One encrypted dump of the Auditus database on this server (native installation, docs/deployment.md). Installed as
# /usr/local/sbin/auditus-backup and run as root: nightly by auditus-backup.timer ("nightly") and before every deployment
# ("pre-deploy"). pg_dump runs as the PostgreSQL superuser over the local socket (peer authentication, no password anywhere), its
# custom-format output is encrypted with age to a PUBLIC key (/etc/auditus/backup-recipient.txt), so this server holds nothing that
# opens a dump; the private key lives only with the owner. A dump is written to a temporary name and renamed when complete, so a
# half-written file never looks like a backup. Next to each dump the key ring folder (/var/lib/auditus/keyring, its keys are
# encrypted with the key ring certificate) is written as <name>.keyring.tar.age, encrypted to the same public key: a restore needs
# the database, that folder and the certificate together. The certificate and its password are never part of a backup (they live in
# the owner's password manager). While a restore is not finished (/etc/auditus/restore-pending) or another Auditus server script holds the lock (/run/kc/auditus.lock) it writes and removes nothing and fails. Backups older than the retention (14 days) are deleted. When the group auditus-fetch exists, the
# folder and the files are readable (never writable) by it, for deploy/fetch-backup.ps1.
#
# Usage: auditus-backup [nightly|pre-deploy]
# Environment (all optional): AUDITUS_BACKUP_DIR, AUDITUS_BACKUP_RECIPIENT, AUDITUS_DATABASE, AUDITUS_BACKUP_RETENTION_DAYS,
# AUDITUS_PG_OS_USER, AUDITUS_KEYRING_DIR, AUDITUS_FETCH_GROUP.

set -euo pipefail
umask 077

readonly kind="${1:-nightly}"
readonly backup_dir="${AUDITUS_BACKUP_DIR:-/srv/auditus/backups}"
readonly recipient_file="${AUDITUS_BACKUP_RECIPIENT:-/etc/auditus/backup-recipient.txt}"
readonly database="${AUDITUS_DATABASE:-auditus}"
readonly retention_days="${AUDITUS_BACKUP_RETENTION_DAYS:-14}"
readonly pg_os_user="${AUDITUS_PG_OS_USER:-postgres}"
readonly name_prefix="auditus"
readonly suffix=".dump.age"
readonly keyring_suffix=".keyring.tar.age"
readonly keyring_dir="${AUDITUS_KEYRING_DIR:-/var/lib/auditus/keyring}"
readonly fetch_group="${AUDITUS_FETCH_GROUP:-auditus-fetch}"

case "$kind" in
  nightly|pre-deploy) ;;
  *) echo "Unknown kind '$kind' (nightly or pre-deploy)." >&2; exit 2 ;;
esac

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

# It holds the lock of the server scripts; a script that already holds it (KC_LOCK_HELD) calls this one.
trap '(( $? == 0 )) || echo "No backup was written." >&2' EXIT
take_server_lock
trap - EXIT

readonly restore_marker="/etc/auditus/restore-pending"
[[ ! -e "$restore_marker" && ! -L "$restore_marker" ]] \
  || { echo "A restore is not finished ($restore_marker); no backup is written and no old one is removed." >&2; exit 1; }

command -v age >/dev/null || { echo "age is not installed." >&2; exit 1; }
command -v pg_dump >/dev/null || { echo "pg_dump is not installed." >&2; exit 1; }
[[ -s "$recipient_file" ]] || { echo "The recipient file $recipient_file is missing or empty." >&2; exit 1; }
[[ "$retention_days" =~ ^[0-9]+$ ]] && (( retention_days >= 1 )) || { echo "AUDITUS_BACKUP_RETENTION_DAYS must be a whole number >= 1." >&2; exit 2; }

cd /
mkdir -p "$backup_dir"
chmod 0700 "$backup_dir"

stamp="$(date -u +%Y%m%dT%H%M%SZ)"
target="$backup_dir/${name_prefix}-${kind}-${stamp}${suffix}"
partial="$target.partial"
keyring_target="$backup_dir/${name_prefix}-${kind}-${stamp}${keyring_suffix}"
keyring_partial="$keyring_target.partial"
trap 'rm -f "$partial" "$keyring_partial"' EXIT

runuser -u "$pg_os_user" -- pg_dump --format=custom --no-owner --no-privileges --dbname="$database" \
  | age --encrypt --recipients-file "$recipient_file" --output "$partial"

[[ -s "$partial" ]] || { echo "The dump is empty." >&2; exit 1; }
if [[ -d "$keyring_dir" ]]; then
  tar -C "$(dirname "$keyring_dir")" -cf - "$(basename "$keyring_dir")"     | age --encrypt --recipients-file "$recipient_file" --output "$keyring_partial"
  [[ -s "$keyring_partial" ]] || { echo "The key ring archive is empty." >&2; exit 1; }
  mv -f "$keyring_partial" "$keyring_target"
else
  echo "No key ring folder $keyring_dir: only the database is saved." >&2
fi
mv -f "$partial" "$target"
trap - EXIT

if getent group "$fetch_group" >/dev/null; then
  chgrp "$fetch_group" "$(dirname "$backup_dir")" "$backup_dir" "$target"
  chmod 0750 "$(dirname "$backup_dir")" "$backup_dir"
  chmod 0640 "$target"
  if [[ -f "$keyring_target" ]]; then chgrp "$fetch_group" "$keyring_target"; chmod 0640 "$keyring_target"; fi
fi

for pattern in "${name_prefix}-*${suffix}" "${name_prefix}-*${keyring_suffix}"; do
  find "$backup_dir" -maxdepth 1 -type f -name "$pattern" -mtime "+$((retention_days - 1))" -delete
  find "$backup_dir" -maxdepth 1 -type f -name "$pattern.partial" -mmin +60 -delete
done

echo "Backup written: $target ($(stat -c %s "$target") bytes)"

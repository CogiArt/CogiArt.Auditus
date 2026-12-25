#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One-time (and repeatable) preparation of an Auditus server for the native installation (docs/deployment.md), run as root on Ubuntu
# 26.04 with the deploy folder of the repository next to it. It never prints a secret and never overwrites one that exists.
#
#  1. Package sources: PostgreSQL (PGDG, the same major version as development), Caddy (official repository; Ubuntu's is too old);
#     unattended-upgrades also takes updates from these two and from Ubuntu's .NET packages.
#  2. Packages: postgresql-<major>, caddy, aspnetcore-runtime-10.0 (framework-dependent, Auditus never bundles .NET), age.
#  3. Users and folders: auditus (API), auditus-stt (speech), /opt/auditus/releases (root, read-only for the services),
#     /var/lib/auditus and /var/lib/auditus-stt (data), /etc/auditus (settings), /srv/auditus/backups (root only).
#  4. PostgreSQL: role and database "auditus", peer authentication over the local socket only (no password; listen_addresses is
#     empty, so PostgreSQL opens no TCP port at all).
#  5. Settings: /etc/auditus/auditus.env and /etc/auditus/stt.env with a generated speech key (0640, group of the service).
#     auditus.env names the installation's time zone (Auditus__TimeZoneId; it decides "today", the day part of the greeting and the
#     quiet hours, while the server itself runs on UTC). An existing auditus.env without the line gets it; one that has it keeps it.
#  6. Key ring certificate (create-keyring-certificate.sh) and the age key pair of the backups: the PUBLIC key stays on the server,
#     the private key is written once to /root/auditus-backup-identity.txt for the owner to move into his password manager.
#  7. systemd units, the backup timer, the reset and setup link commands, the Caddyfile with an EMPTY allowlist (every client gets 403). Caddy reaches
#     the API over the unix socket /run/auditus/api.sock: auditus-proxy is the primary group of auditus-api and caddy its only other
#     member.
#     An older auditus.env that still trusts a loopback proxy (TrustedProxyNetwork=127.0.0.1/32) loses that line.
#     The user auditus-fetch (group auditus-fetch) may only run auditus-fetch-serve over SSH: read the encrypted backups.
#  8. Docker (not used by the native installation) is stopped and disabled, not removed.
#
# Usage (as root): server-setup.sh <public-host> [postgres-major] [time-zone, default Europe/Zurich]

set -euo pipefail
umask 022

readonly host="${1:?public host name, e.g. auditus.example.ch}"
readonly pg_major="${2:-19}"
readonly time_zone="${3:-Europe/Zurich}"
readonly here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly codename="$(. /etc/os-release && echo "$VERSION_CODENAME")"

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
[[ "$host" =~ ^[a-z0-9.-]+\.[a-z]{2,}$ ]] || { echo "'$host' is not a host name." >&2; exit 2; }
[[ "$time_zone" =~ ^[A-Za-z0-9_+/-]+$ && -f "/usr/share/zoneinfo/$time_zone" ]] || { echo "'$time_zone' is not a time zone." >&2; exit 2; }

echo "== 1. Package sources"
apt-get update -qq
apt-get install -y -qq ca-certificates curl gnupg postgresql-common debian-keyring debian-archive-keyring apt-transport-https >/dev/null
if [[ ! -f /etc/apt/sources.list.d/pgdg.sources && ! -f /etc/apt/sources.list.d/pgdg.list ]]; then
  /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh -y >/dev/null
fi
if [[ ! -f /etc/apt/sources.list.d/caddy-stable.list ]]; then
  curl -fsSL https://dl.cloudsmith.io/public/caddy/stable/gpg.key | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -fsSL https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt -o /etc/apt/sources.list.d/caddy-stable.list
  chmod 0644 /usr/share/keyrings/caddy-stable-archive-keyring.gpg /etc/apt/sources.list.d/caddy-stable.list
fi
install -m 0644 "$here/unattended-upgrades-auditus.conf" /etc/apt/apt.conf.d/52distill-unattended-upgrades
apt-get update -qq

echo "== 2. Packages"
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq "postgresql-$pg_major" caddy aspnetcore-runtime-10.0 age openssl >/dev/null

echo "== 3. Users and folders"
id auditus >/dev/null 2>&1 || useradd --system --home-dir /var/lib/auditus --shell /usr/sbin/nologin auditus
id auditus-stt >/dev/null 2>&1 || useradd --system --home-dir /var/lib/auditus-stt --shell /usr/sbin/nologin auditus-stt
install -d -o root -g root -m 0755 /opt/auditus /opt/auditus/releases
install -d -o auditus -g auditus -m 0700 /var/lib/auditus
install -d -o auditus-stt -g auditus-stt -m 0700 /var/lib/auditus-stt /var/lib/auditus-stt/models
install -d -o root -g root -m 0755 /etc/auditus
getent group auditus-proxy >/dev/null || groupadd --system auditus-proxy
getent group auditus-fetch >/dev/null || groupadd --system auditus-fetch
id auditus-fetch >/dev/null 2>&1 || useradd --system --gid auditus-fetch --home-dir /var/lib/auditus-fetch --create-home   --shell /bin/sh auditus-fetch
install -d -o root -g auditus-fetch -m 0750 /srv/auditus /srv/auditus/backups
install -d -o root -g auditus-fetch -m 0750 /var/lib/auditus-fetch/.ssh
touch /var/lib/auditus-fetch/.ssh/authorized_keys
chown root:auditus-fetch /var/lib/auditus-fetch/.ssh/authorized_keys && chmod 0640 /var/lib/auditus-fetch/.ssh/authorized_keys

echo "== 4. PostgreSQL"
systemctl enable --now "postgresql@${pg_major}-main" >/dev/null 2>&1 || systemctl enable --now postgresql >/dev/null
cd /
if ! runuser -u postgres -- psql -tAqc "SELECT 1 FROM pg_roles WHERE rolname = 'auditus'" | grep -q 1; then
  runuser -u postgres -- psql -qc "CREATE ROLE auditus LOGIN"
fi
if ! runuser -u postgres -- psql -tAqc "SELECT 1 FROM pg_database WHERE datname = 'auditus'" | grep -q 1; then
  runuser -u postgres -- psql -qc "CREATE DATABASE auditus OWNER auditus ENCODING 'UTF8' TEMPLATE template0"
fi
# On every run: only the owner role and the superuser may connect, whatever other databases share this PostgreSQL.
runuser -u postgres -- psql -qc "REVOKE CONNECT ON DATABASE auditus FROM PUBLIC"
listen_addresses="$(runuser -u postgres -- psql -tAqc "SHOW listen_addresses")"   || { echo "Could not read listen_addresses from PostgreSQL." >&2; exit 1; }
if [[ "$listen_addresses" != "" ]]; then
  runuser -u postgres -- psql -qc "ALTER SYSTEM SET listen_addresses = ''"
  systemctl restart "postgresql@${pg_major}-main"
fi

echo "== 5. Settings"
if [[ ! -f /etc/auditus/auditus.env ]]; then
  stt_key="$(openssl rand -hex 32)"
  ( umask 027
    cat > /etc/auditus/auditus.env <<EOF
Auditus__Deployment__Mode=Internet
Auditus__Deployment__PublicOrigin=https://$host
Security__KeyRingPath=/var/lib/auditus/keyring
ConnectionStrings__Default=Host=/var/run/postgresql;Database=auditus;Username=auditus
Auditus__Speech__LocalSttUrl=http://127.0.0.1:5095/
Auditus__Speech__ApiKey=$stt_key
EOF
    printf 'Stt__ApiKey=%s\n' "$stt_key" > /etc/auditus/stt.env )
  unset stt_key
fi
sed -i '/^Auditus__Deployment__TrustedProxyNetwork=127\.0\.0\.1\/32$/d' /etc/auditus/auditus.env
if ! grep -q '^Auditus__TimeZoneId=' /etc/auditus/auditus.env; then
  [[ -z "$(tail -c1 /etc/auditus/auditus.env)" ]] || echo >> /etc/auditus/auditus.env
  printf 'Auditus__TimeZoneId=%s\n' "$time_zone" >> /etc/auditus/auditus.env
fi
chown root:auditus /etc/auditus/auditus.env && chmod 0640 /etc/auditus/auditus.env
chown root:auditus-stt /etc/auditus/stt.env && chmod 0640 /etc/auditus/stt.env

echo "== 6. Key ring certificate and backup key"
[[ -f /etc/auditus/keyring-certificate.pfx ]] || bash "$here/create-keyring-certificate.sh"
if [[ ! -s /etc/auditus/backup-recipient.txt ]]; then
  ( umask 077; age-keygen -o /root/auditus-backup-identity.txt 2>/dev/null )
  age-keygen -y /root/auditus-backup-identity.txt > /etc/auditus/backup-recipient.txt
  chmod 0644 /etc/auditus/backup-recipient.txt
  echo "Backup private key written to /root/auditus-backup-identity.txt: store it in the password manager, then: shred -u /root/auditus-backup-identity.txt"
fi

echo "== 7. Units, commands, Caddy"
install -m 0755 "$here/backup.sh" /usr/local/sbin/auditus-backup
install -m 0755 "$here/auditus-reset-owner" /usr/local/sbin/auditus-reset-owner
install -m 0755 "$here/auditus-restore" /usr/local/sbin/auditus-restore
install -m 0755 "$here/auditus-owner" /usr/local/sbin/auditus-owner
install -m 0755 "$here/auditus-house-hosts" /usr/local/sbin/auditus-house-hosts
install -m 0755 "$here/auditus-setup-link" /usr/local/sbin/auditus-setup-link
install -m 0755 "$here/install-release.sh" /usr/local/sbin/auditus-install-release
install -m 0755 "$here/fetch-serve.sh" /usr/local/sbin/auditus-fetch-serve
install -d -o root -g root -m 0755 /usr/local/lib/auditus
install -m 0755 "$here/run-command.sh" /usr/local/lib/auditus/run-command.sh
install -m 0644 "$here/systemd/auditus-api.service" "$here/systemd/auditus-stt.service" \
  "$here/systemd/auditus-backup.service" "$here/systemd/auditus-backup.timer" /etc/systemd/system/
sed "s/^AUDITUS_HOST {/$host {/" "$here/Caddyfile" > /etc/caddy/Caddyfile
if [[ ! -f /etc/caddy/auditus-allowlist.caddy ]]; then
  printf '# Owner addresses that reach Auditus until gate L7. Empty: every client gets 403.\n# Format: see caddy-allowlist.caddy.example in the repository.\n' \
    > /etc/caddy/auditus-allowlist.caddy
fi
chmod 0644 /etc/caddy/Caddyfile /etc/caddy/auditus-allowlist.caddy
usermod -aG auditus-proxy caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null
systemctl daemon-reload
systemctl enable auditus-api auditus-stt >/dev/null 2>&1
systemctl enable --now auditus-backup.timer caddy >/dev/null 2>&1
systemctl restart caddy

echo "== 8. Docker off"
for unit in docker.service docker.socket containerd.service; do
  systemctl disable --now "$unit" >/dev/null 2>&1 || true
done

echo "Server prepared. Next: deploy a release with deploy/deploy.ps1; at its end it shows the setup link."

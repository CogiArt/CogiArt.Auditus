#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Runs the key ring check of install-release.sh with the real systemd-run and exactly its properties (the function key_ring_answer is
# read out of the script) against a published API: "empty" without a key ring folder, "yes" once the API has written its key, "no" with
# another certificate. It creates the user auditus, /etc/auditus and /var/lib/auditus and removes them again, so it refuses to run
# where one of them exists. For a throwaway CI runner only, never for a server.
#
# Usage (as root): KEYCHECK_DB=<connection string of an empty database> DOTNET=<dotnet> key-ring-check-systemd.sh <published API folder>

set -euo pipefail

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
[[ $# -eq 1 && -f "$1/CogiArt.Auditus.Api.dll" && -n "${KEYCHECK_DB:-}" ]] \
  || { echo "Usage: KEYCHECK_DB=... key-ring-check-systemd.sh <published API folder>" >&2; exit 2; }
if id auditus >/dev/null 2>&1 || [[ -e /etc/auditus || -e /var/lib/auditus ]]; then
  echo "This machine has an Auditus user or folder; this test does not run here." >&2
  exit 1
fi

script="$(cd "$(dirname "$0")/.." && pwd)/install-release.sh"
eval "$(sed -n '/^key_ring_answer() {$/,/^}$/p' "$script")"
[[ -x /usr/bin/dotnet ]] || ln -s "${DOTNET:?}" /usr/bin/dotnet

pid=""
release="$(mktemp -d /opt/auditus-keycheck.XXXXXX)"
cleanup() {
  [[ -z "$pid" ]] || kill "$pid" 2>/dev/null || true
  wait 2>/dev/null || true
  rm -rf -- "$release" /etc/auditus /var/lib/auditus
  userdel auditus 2>/dev/null || true
}
trap cleanup EXIT

useradd --system --user-group --home-dir /var/lib/auditus --shell /usr/sbin/nologin auditus
install -d -o auditus -g auditus -m 0700 /var/lib/auditus
install -d -o root -g root -m 0755 /etc/auditus
chmod 0755 "$release"
cp -r "$1" "$release/api"
chmod -R a+rX "$release/api"
: > "$release/release.env"

certificate() {
  openssl req -x509 -newkey rsa:3072 -nodes -days 2 -subj "/CN=Auditus key ring check" \
    -keyout "$release/key.pem" -out "$release/cert.pem" 2>/dev/null
  openssl pkcs12 -export -inkey "$release/key.pem" -in "$release/cert.pem" -passout pass: -out /etc/auditus/keyring-certificate.pfx
  chown root:auditus /etc/auditus/keyring-certificate.pfx
  chmod 0640 /etc/auditus/keyring-certificate.pfx
}

# expect <answer> <exit code>
expect() {
  local answer status=0
  answer="$(key_ring_answer "$release")" || status=$?
  [[ "$answer" == "$1" && $status -eq $2 ]] \
    || { echo "FAIL: the key ring check answers '$answer' (exit $status), expected '$1' (exit $2)." >&2; exit 1; }
  echo "ok: the key ring check answers $1 under systemd-run."
}

certificate
cat > /etc/auditus/auditus.env <<EOF
Auditus__Deployment__Mode=Internet
Auditus__Deployment__PublicOrigin=https://auditus.example.org
Security__KeyRingPath=/var/lib/auditus/keyring
Security__KeyRingCertificatePath=/etc/auditus/keyring-certificate.pfx
EOF

expect empty 2

install -d -o auditus -g auditus -m 0750 /var/lib/auditus/run
( cd "$release/api" && exec runuser -u auditus -- env ASPNETCORE_ENVIRONMENT=Production HOME=/var/lib/auditus \
    Auditus__Deployment__Mode=Internet Auditus__Deployment__PublicOrigin=https://auditus.example.org \
    Security__KeyRingPath=/var/lib/auditus/keyring Security__KeyRingCertificatePath=/etc/auditus/keyring-certificate.pfx \
    ConnectionStrings__Default="$KEYCHECK_DB" Urls=http://unix:/var/lib/auditus/run/api.sock \
    Auditus__PollingEnabled=false Helpers__SupervisorEnabled=false Helpers__DataPath=/var/lib/auditus/helpers \
    Auditus__Speech__LocalSttUrl=http://127.0.0.1:9/ \
    /usr/bin/dotnet CogiArt.Auditus.Api.dll ) >"$release/api.log" 2>&1 &
pid=$!
for _ in $(seq 120); do
  [[ -S /var/lib/auditus/run/api.sock ]] && compgen -G "/var/lib/auditus/keyring/key-*.xml" >/dev/null && break
  kill -0 "$pid" 2>/dev/null || break
  sleep 1
done
compgen -G "/var/lib/auditus/keyring/key-*.xml" >/dev/null \
  || { echo "FAIL: the API wrote no key." >&2; tail -n 40 "$release/api.log" >&2; exit 1; }
kill "$pid"
wait "$pid" 2>/dev/null || true
pid=""

expect yes 0
certificate
expect no 1

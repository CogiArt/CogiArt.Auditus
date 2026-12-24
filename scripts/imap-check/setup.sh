#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Prepares a throw-away mail server for imap-check.mjs on a disposable Linux machine (it writes /etc/hosts and stops the system's
# Dovecot, so never run it on a computer you use): an own certificate authority with a revocation list, one good and four bad server
# certificates, and Dovecot with one address per certificate.
# $1: work folder. MAIL_PASSWORD: password of every mailbox. CRL_URL: where imap-check.mjs serves the revocation list.
set -euo pipefail

work="$1"
: "${MAIL_PASSWORD:?}" "${CRL_URL:?}"
mkdir -p "$work/pki" "$work/mail"
cd "$work/pki"

make_authority() {
  local name="$1"
  mkdir "$name"
  touch "$name/index.txt"
  echo 1000 > "$name/serial"
  echo 1000 > "$name/crlnumber"
  cat > "$name/ca.cnf" <<CNF
[ca]
default_ca = this
[this]
dir = $PWD/$name
database = \$dir/index.txt
serial = \$dir/serial
crlnumber = \$dir/crlnumber
new_certs_dir = \$dir
certificate = \$dir/ca.pem
private_key = \$dir/ca.key
default_md = sha256
default_days = 2
default_crl_days = 2
policy = any
copy_extensions = none
unique_subject = no
[any]
commonName = supplied
CNF
  openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj "/CN=Auditus IMAP check $name" -keyout "$name/ca.key" -out "$name/ca.pem" \
    -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' 2>/dev/null
}

# $1 file name, $2 authority, $3 host name in the certificate, further arguments: options of "openssl ca"
make_certificate() {
  local name="$1" authority="$2" host="$3"
  shift 3
  openssl req -newkey rsa:2048 -nodes -subj "/CN=$host" -keyout "$name.key" -out "$name.csr" 2>/dev/null
  cat > "$name.ext" <<EXT
basicConstraints = critical,CA:FALSE
keyUsage = critical,digitalSignature,keyEncipherment
extendedKeyUsage = serverAuth
subjectAltName = DNS:$host
crlDistributionPoints = URI:$CRL_URL
authorityKeyIdentifier = keyid
EXT
  openssl ca -batch -notext -config "$authority/ca.cnf" -in "$name.csr" -out "$name.pem" -extfile "$name.ext" "$@" 2>/dev/null
}

make_authority trusted
make_authority unknown
make_certificate good trusted mail.test
make_certificate wrong-name trusted somebody-else.test
make_certificate unknown-authority unknown unknown-authority.test
make_certificate revoked trusted revoked.test
make_certificate expired trusted expired.test -startdate 20250101000000Z -enddate 20250201000000Z
openssl ca -config trusted/ca.cnf -revoke revoked.pem 2>/dev/null
openssl ca -config trusted/ca.cnf -gencrl -out trusted/ca.crl.pem 2>/dev/null
openssl crl -in trusted/ca.crl.pem -outform DER -out trusted/ca.crl

sudo tee -a /etc/hosts > /dev/null <<'HOSTS'
127.0.0.2 mail.test
127.0.0.3 wrong-name.test
127.0.0.4 unknown-authority.test
127.0.0.5 revoked.test
127.0.0.6 expired.test
HOSTS

cat > "$work/dovecot.conf" <<CONF
protocols = imap
listen = 127.0.0.2,127.0.0.3,127.0.0.4,127.0.0.5,127.0.0.6
base_dir = $work/run
state_dir = $work/state
log_path = $work/dovecot.log
ssl = required
disable_plaintext_auth = yes
auth_mechanisms = plain
mail_location = maildir:$work/mail/%n
ssl_cert = <$work/pki/good.pem
ssl_key = <$work/pki/good.key
passdb {
  driver = static
  args = password=$MAIL_PASSWORD
}
userdb {
  driver = static
  args = uid=$(id -u) gid=$(id -g) home=$work/mail/%n
}
local 127.0.0.3 {
  ssl_cert = <$work/pki/wrong-name.pem
  ssl_key = <$work/pki/wrong-name.key
}
local 127.0.0.4 {
  ssl_cert = <$work/pki/unknown-authority.pem
  ssl_key = <$work/pki/unknown-authority.key
}
local 127.0.0.5 {
  ssl_cert = <$work/pki/revoked.pem
  ssl_key = <$work/pki/revoked.key
}
local 127.0.0.6 {
  ssl_cert = <$work/pki/expired.pem
  ssl_key = <$work/pki/expired.key
}
CONF

sudo systemctl stop dovecot.socket dovecot.service 2>/dev/null || true
sudo dovecot -c "$work/dovecot.conf"
echo "test mail server ready"

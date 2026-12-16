#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Signs every package of packages/index.json with the publisher key and updates its hash, size and "signed" in the index.
# Refuses a key whose public half is not deploy/distill-plugin-signing.pub, because Distill would not accept the signature.
# Called by .github/workflows/plugin-sign.yml. Never prints the key.
# Usage: DISTILL_PLUGIN_SIGNING_KEY=<private key, PEM> sign-packages.sh <packages folder> <public key file> <distill-plugin.dll>
set -euo pipefail
umask 077

packages="$1"
public_key_file="$2"
cli="$3"
: "${DISTILL_PLUGIN_SIGNING_KEY:?the secret DISTILL_PLUGIN_SIGNING_KEY is missing}"

key_file="$(mktemp)"
trap 'rm -f "$key_file"' EXIT
printf '%s\n' "$DISTILL_PLUGIN_SIGNING_KEY" > "$key_file"
unset DISTILL_PLUGIN_SIGNING_KEY

expected="$(tr -d '[:space:]' < "$public_key_file")"
actual="$(openssl pkey -in "$key_file" -pubout -outform DER | base64 -w0)"
if [ -z "$expected" ] || [ "$actual" != "$expected" ]; then
  echo "The key does not belong to $public_key_file. Nothing was signed." >&2
  exit 1
fi

index="$packages/index.json"
for name in $(jq -r '.packages[].download' "$index"); do
  zip="$packages/$name"
  hash="$(jq -r --arg name "$name" '.packages[] | select(.download == $name) | .sha256' "$index")"
  echo "$hash  $zip" | sha256sum --check --quiet
  dotnet "$cli" sign "$zip" --key "$key_file"
  jq --indent 2 --arg name "$name" --arg hash "$(sha256sum "$zip" | cut -d' ' -f1)" --argjson size "$(stat -c %s "$zip")" \
    '(.packages[] | select(.download == $name)) |= (.sha256 = $hash | .size = $size | .signed = true)' "$index" > "$index.new"
  cat "$index.new" > "$index"
  rm "$index.new"
done

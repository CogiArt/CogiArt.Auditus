#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds one Auditus release for linux-x64 on the build runner (never on the Auditus server): the UI (production build into the API's
# wwwroot), the API (dotnet publish, framework-dependent: the server's aspnetcore-runtime-10.0 runs it), the WhatsApp helper
# (Go, linux/amd64, the flags of CogiArt.Auditus.Helpers/scripts/build-release.ps1, with the toolchain pinned in go.mod, downloaded
# into the work folder and checked against go.dev's SHA-256), and Klacks.Stt at the tag of deploy/stt-version. The result is
# <work>/out/auditus-<version>.tar.gz plus a .sha256 file; RELEASE inside names the commit, the versions and the SHA-256 of the
# helper; deploy/app.conf (what the release can do) goes along under the same path; INSTALL-WITH-AI.md (the guide for an AI assistant that helps with an installation) lies at the top of the archive.
# The channel vault's browser extension is built with the store build (npm ci --ignore-scripts, npm run build:store into the work
# folder): its Chromium and Firefox packages, each with its own manifest, are copied as api/vault-extension/auditus-channel-vault-
# chromium.zip and -firefox.zip (manifest.json at the top of each zip, outside wwwroot, so only the owner's route
# GET /api/vault/extension/{chromium|firefox} hands them out); RELEASE names the SHA-256 of both. Klacks.Stt must be exactly the commit of deploy/stt-commit (a
# moved tag stops the build). The UI packages install with
# --ignore-scripts (no install script of a dependency runs on the runner). The Go archive is checked against the SHA-256 that go.dev
# lists (trust in go.dev, not a pinned hash). Called by deploy/deploy.ps1 under the runner's heavy lock; the source comes from a git bundle (the branch is never pushed).
# The Signal helper auditus-sm is not built here: deploy.ps1 brings the linux-amd64 binary and its notices from the sm-build
# release named in deploy/auditus-sm.pin; both must match the SHA-256 values pinned there for the bundled commit.
# The CogiArt.Common library (git submodule common/CogiArt.Common) is not part of the Auditus bundle: when the commit pins it (a gitlink),
# deploy.ps1 sends a second git bundle of the library; this script clones it into the source tree, checks out exactly the gitlink commit
# (a missing bundle or a bundle without that commit stops the build; the runner never fetches the library from GitHub), checks that the
# published API carries CogiArt.Common.Api.dll and names the commit as "common" in RELEASE.
#
# Usage: build-release.sh <work-folder> <bundle-file> <commit> <auditus-sm-binary> <auditus-sm-notices> [<cogiart-common-bundle>]

set -euo pipefail
umask 022

readonly work="${1:?work folder}"
readonly bundle="${2:?git bundle}"
readonly commit="${3:?commit}"
readonly sm_binary="${4:?auditus-sm binary}"
readonly sm_notices="${5:?auditus-sm notices}"
readonly common_bundle="${6:-}"
readonly common_path="common/CogiArt.Common"
readonly stt_repository="https://github.com/HeribertG/Klacks.Stt.git"
readonly go_downloads="https://go.dev/dl"

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NG_CLI_ANALYTICS=false

src="$work/src"
out="$work/out"
rm -rf "$src" "$out" "$work/stt-src"
mkdir -p "$out"
git clone --quiet "$bundle" "$src"
git -C "$src" -c advice.detachedHead=false checkout --quiet "$commit"

common_commit=""
common_entry="$(git -C "$src" ls-tree "$commit" "$common_path")"
if [[ -n "$common_entry" ]]; then
  echo "== CogiArt.Common"
  read -r common_mode common_type common_commit _ <<< "$common_entry"
  [[ "$common_mode" == "160000" && "$common_type" == "commit" && "$common_commit" =~ ^[0-9a-f]{40}$ ]] \
    || { echo "$common_path is no submodule gitlink." >&2; exit 1; }
  [[ -n "$common_bundle" && -s "$common_bundle" ]] \
    || { echo "$common_path is pinned to $common_commit, but no CogiArt.Common bundle was given." >&2; exit 1; }
  common_src="$src/$common_path"
  rm -rf "$common_src"
  git clone --quiet --no-checkout "$common_bundle" "$common_src"
  git -C "$common_src" cat-file -e "$common_commit^{commit}" 2>/dev/null \
    || { echo "The CogiArt.Common bundle does not hold the pinned commit $common_commit." >&2; exit 1; }
  git -C "$common_src" -c advice.detachedHead=false checkout --quiet "$common_commit"
  [[ "$(git -C "$common_src" rev-parse HEAD)" == "$common_commit" ]] \
    || { echo "$common_path is not the pinned commit $common_commit." >&2; exit 1; }
  [[ -f "$common_src/README.md" && -f "$common_src/CogiArt.Common.Api/CogiArt.Common.Api.csproj" && -d "$common_src/CogiArt.Common.Ui/src" ]] \
    || { echo "The CogiArt.Common checkout lacks README.md, CogiArt.Common.Api or CogiArt.Common.Ui/src." >&2; exit 1; }
fi

stt_version="$(tr -d '[:space:]' < "$src/deploy/stt-version")"
[[ "$stt_version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "deploy/stt-version is not X.Y.Z." >&2; exit 1; }
stt_commit="$(tr -d '[:space:]' < "$src/deploy/stt-commit")"
[[ "$stt_commit" =~ ^[0-9a-f]{40}$ ]] || { echo "deploy/stt-commit is not a full commit hash." >&2; exit 1; }
version="$(git -C "$src" show -s --format=%cd --date=format-local:%Y%m%d-%H%M%S "$commit")-$(git -C "$src" rev-parse --short=10 "$commit")"
stage="$out/auditus-$version"
mkdir -p "$stage/api" "$stage/helpers" "$stage/stt"

echo "== Go toolchain"
go_version="$(awk '/^toolchain /{print $2}' "$src/CogiArt.Auditus.Helpers/go.mod")"
[[ "$go_version" =~ ^go[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "No pinned Go toolchain in go.mod." >&2; exit 1; }
go_root="$work/go/$go_version"
if [[ ! -x "$go_root/bin/go" ]]; then
  archive="$go_version.linux-amd64.tar.gz"
  expected="$(curl -fsSL "$go_downloads/?mode=json&include=all" \
    | python3 -c "import json,sys; v=sys.argv[1]; a=sys.argv[2]; print(next(f['sha256'] for r in json.load(sys.stdin) if r['version']==v for f in r['files'] if f['filename']==a))" \
      "$go_version" "$archive")"
  curl -fsSL -o "$work/$archive" "$go_downloads/$archive"
  echo "$expected  $work/$archive" | sha256sum --check --quiet
  mkdir -p "$go_root"
  tar -xzf "$work/$archive" -C "$go_root" --strip-components=1
  rm -f "$work/$archive"
fi

# The web UI links to the source code of exactly this commit.
printf "export const BUILD_INFO_VALUE = { version: '%s', buildKey: '%s' };\n" \
  "$version" "$(git -C "$src" rev-parse "$commit")" > "$src/CogiArt.Auditus.Ui/src/build-info.ts"

echo "== UI"
( cd "$src/CogiArt.Auditus.Ui" && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error && npm run build --silent )
[[ -s "$src/CogiArt.Auditus.Api/wwwroot/index.html" ]] || { echo "The UI build left no index.html." >&2; exit 1; }
# The helper below is built with the state of the tree in it; only the web UI needs the filled file.
git -C "$src" checkout -q -- CogiArt.Auditus.Ui/src/build-info.ts

echo "== API"
dotnet publish "$src/CogiArt.Auditus.Api/CogiArt.Auditus.Api.csproj" -c Release -r linux-x64 --self-contained false \
  -p:UseAppHost=false -o "$stage/api" -v quiet -nologo
rm -f "$stage/api/appsettings.Development.json"
if [[ -n "$common_commit" ]]; then
  [[ -s "$stage/api/CogiArt.Common.Api.dll" ]] || { echo "The API publish carries no CogiArt.Common.Api.dll." >&2; exit 1; }
fi

echo "== Vault extension"
extension_folder="$stage/api/vault-extension"
extension_store="$(realpath -m "$work/extension-store")"
extension_version="$(python3 -c 'import json, sys; print(json.load(open(sys.argv[1]))["version"])' "$src/CogiArt.Auditus.Extension/package.json")"
[[ "$extension_version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "CogiArt.Auditus.Extension/package.json has no X.Y.Z version." >&2; exit 1; }
( cd "$src/CogiArt.Auditus.Extension" && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error \
  && npm run build:store --silent -- --out "$extension_store" )
mkdir -p "$extension_folder"
for target in chromium firefox; do
  package="$extension_store/auditus-channel-vault-$extension_version-$target.zip"
  [[ -s "$package" ]] || { echo "The store build left no $target package." >&2; exit 1; }
  install -m 0644 "$package" "$extension_folder/auditus-channel-vault-$target.zip"
done
extension_chromium_sha="$(sha256sum "$extension_folder/auditus-channel-vault-chromium.zip" | cut -d' ' -f1)"
extension_firefox_sha="$(sha256sum "$extension_folder/auditus-channel-vault-firefox.zip" | cut -d' ' -f1)"

echo "== WhatsApp helper"
( cd "$src/CogiArt.Auditus.Helpers" \
  && env GOTOOLCHAIN=local CGO_ENABLED=0 GOFLAGS= GOOS=linux GOARCH=amd64 GOAMD64=v1 PATH="$go_root/bin:$PATH" \
       GOPATH="$work/gopath" GOCACHE="$work/gocache" \
       go build -trimpath -buildvcs=true -ldflags='-s -w -buildid=' -o "$stage/helpers/auditus-wa" ./cmd/auditus-wa )
helper_sha="$(sha256sum "$stage/helpers/auditus-wa" | cut -d' ' -f1)"

echo "== Signal helper (prebuilt by sm-build)"
sm_pin_file="$src/deploy/auditus-sm.pin"
[[ -f "$sm_pin_file" ]] || { echo "deploy/auditus-sm.pin is missing." >&2; exit 1; }
sm_tag="$(awk '$1 == "tag" { print $2 }' "$sm_pin_file")"
sm_pin="$(awk '$1 == "sha256" { print $2 }' "$sm_pin_file")"
sm_notices_pin="$(awk '$1 == "notices-sha256" { print $2 }' "$sm_pin_file")"
[[ "$sm_tag" =~ ^auditus-sm-v[0-9]{4}\.[0-9]{2}\.[0-9]+$ && "$sm_pin" =~ ^[0-9a-f]{64}$ && "$sm_notices_pin" =~ ^[0-9a-f]{64}$ ]] \
  || { echo "deploy/auditus-sm.pin needs tag, sha256 and notices-sha256." >&2; exit 1; }
sm_sha="$(sha256sum "$sm_binary" | cut -d' ' -f1)"
[[ "$sm_sha" == "$sm_pin" ]] || { echo "auditus-sm differs from deploy/auditus-sm.pin." >&2; exit 1; }
[[ "$(sha256sum "$sm_notices" | cut -d' ' -f1)" == "$sm_notices_pin" ]] || { echo "The auditus-sm notices differ from deploy/auditus-sm.pin." >&2; exit 1; }
install -m 0755 "$sm_binary" "$stage/helpers/auditus-sm"
install -m 0644 "$sm_notices" "$stage/helpers/THIRD-PARTY-NOTICES-auditus-sm.txt"

echo "== Klacks.Stt $stt_version"
git clone --quiet --depth 1 --branch "v$stt_version" "$stt_repository" "$work/stt-src"
[[ "$(git -C "$work/stt-src" rev-parse HEAD)" == "$stt_commit" ]]   || { echo "Klacks.Stt v$stt_version is not the pinned commit of deploy/stt-commit." >&2; exit 1; }
dotnet publish "$work/stt-src/Klacks.Stt/Klacks.Stt.csproj" -c Release -r linux-x64 --self-contained false \
  -p:UseAppHost=false -o "$stage/stt" -v quiet -nologo
rm -f "$stage/stt/appsettings.Development.json"

install -m 0644 "$src/INSTALL-WITH-AI.md" "$stage/INSTALL-WITH-AI.md"
install -D -m 0644 "$src/deploy/app.conf" "$stage/deploy/app.conf"

cat > "$stage/RELEASE" <<EOF
version $version
commit $(git -C "$src" rev-parse "$commit")
stt $stt_version
stt-commit $stt_commit
go $go_version
auditus-wa-sha256 $helper_sha
auditus-sm-tag $sm_tag
auditus-sm-sha256 $sm_sha
vault-extension-chromium-sha256 $extension_chromium_sha
vault-extension-firefox-sha256 $extension_firefox_sha
keyring-check 1
after-restore 1
derived-sessions 1
app-access 1
shared-ai 1
EOF
if [[ -n "$common_commit" ]]; then
  echo "common $common_commit" >> "$stage/RELEASE"
fi

tar -C "$out" -czf "$out/auditus-$version.tar.gz" "auditus-$version"
( cd "$out" && sha256sum "auditus-$version.tar.gz" > "auditus-$version.tar.gz.sha256" )
rm -rf "$stage"
echo "RELEASE_FILE=$out/auditus-$version.tar.gz"

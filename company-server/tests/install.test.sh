#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Argument checks of install-server.sh (it stops before touching the system); its test mode needs every path and refuses system paths.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
installer="$repo/company-server/install-server.sh"

test_refuses_missing_or_bad_arguments() (
  new_root
  local cert="$root/fullchain.pem" key="$root/privkey.pem" dns="$root/dns.env"
  touch "$cert" "$key" "$dns"
  for args in "" "--base-domain auditus.firma.ch" "--base-domain bad --certificate http --acme-email it@firma.ch" \
              "--base-domain auditus.firma.ch --certificate ftp --acme-email it@firma.ch" \
              "--base-domain auditus.firma.ch --certificate own --acme-email it@firma.ch" \
              "--base-domain auditus.firma.ch --certificate own --acme-email it@firma.ch --own-certificate $cert" \
              "--base-domain auditus.firma.ch --certificate dns --acme-email it@firma.ch" \
              "--base-domain auditus.firma.ch --certificate dns --acme-email it@firma.ch --caddy-image caddy:2 --dns-env $dns" \
              "--base-domain auditus.firma.ch --certificate http --acme-email not-a-mail" \
              "--base-domain auditus.firma.ch --certificate http --acme-email it@firma.ch --subnet-base 8.8.0.0" \
              "--base-domain auditus.firma.ch --certificate http --acme-email it@firma.ch --speech-models maybe" \
              "--base-domain auditus.firma.ch --certificate http --acme-email it@firma.ch --unknown x" \
              "--base-domain auditus.firma.ch --certificate http --acme-email it\$(id)@firma.ch" \
              "--base-domain auditus.firma.ch --certificate dns --acme-email it@firma.ch --caddy-image x}y@sha256:$(printf '%064d' 1) --dns-env $dns" \
              "--base-domain auditus.firma.ch --certificate http --acme-email"; do
    # shellcheck disable=SC2086
    ! AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" $args > /dev/null 2>&1 || assert_eq accepted refused "args: $args"
  done
  AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain auditus.firma.ch --certificate http --acme-email it@firma.ch > /dev/null 2>&1 \
    || assert_eq refused accepted "good arguments (http)"
  AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain auditus.firma.ch --certificate own --acme-email it@firma.ch \
    --own-certificate "$cert" --own-key "$key" --speech-models no > /dev/null 2>&1 || assert_eq refused accepted "good arguments (own)"
  AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain auditus.firma.ch --certificate dns --acme-email it@firma.ch \
    --caddy-image "caddy@sha256:$(printf '%064d' 1)" --dns-env "$dns" > /dev/null 2>&1 || assert_eq refused accepted "good arguments (dns)"
)

test_the_check_only_mode_writes_nothing() (
  new_root
  AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain auditus.firma.ch --certificate http --acme-email it@firma.ch > /dev/null 2>&1
  assert_eq "$(find "$root" -newer "$STUB_CALLS" -type f | wc -l)" "0" "no file written"
  assert_eq "$(<"$STUB_CALLS")" "" "no docker call"
)

test_test_mode_needs_every_path_and_refuses_system_paths() (
  new_root
  local -a good=(--base-domain auditus.firma.ch --certificate http --acme-email it@firma.ch)
  local variable moved
  for variable in AUDITUS_COMPANY_ETC AUDITUS_COMPANY_OPT AUDITUS_BACKUP_IDENTITY; do
    ! env -u "$variable" AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 || assert_eq accepted refused "$variable unset"
    for moved in /etc/auditus-company /opt/x //etc/x "$root/../../../../../../etc/x" relative/x /root/auditus-company-backup-identity.txt /usr/local/sbin/x; do
      ! env "$variable=$moved" AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 || assert_eq accepted refused "$variable at $moved"
    done
  done
  ! AUDITUS_INSTALL_HOST_INTEGRATION=yes AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 \
    || assert_eq accepted refused "host integration must be 0 or 1"
  env -u AUDITUS_INSTALL_HOST_INTEGRATION AUDITUS_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 \
    || assert_eq refused accepted "the paths of the test root"
)

test_refuses_missing_or_bad_arguments
test_the_check_only_mode_writes_nothing
test_test_mode_needs_every_path_and_refuses_system_paths
finish

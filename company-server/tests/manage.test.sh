#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# list, reset-owner, set-ai-key, lock-ai and allow of auditus-instance, against the docker stub.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/auditus-instance"

with_two() { new_root; bash "$tool" create anna anna.auditus.test < /dev/null > /dev/null 2>&1; bash "$tool" create bob bob.auditus.test < /dev/null > /dev/null 2>&1; : > "$STUB_CALLS"; }

test_set_ai_key_all_reaches_every_instance_with_stdin_only() (
  with_two
  printf 'sk-new\n' | bash "$tool" set-ai-key openai --all > /dev/null 2>&1
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "exec -T auditus-anna dotnet /app/CogiArt.Auditus.Api.dll --set-ai-key openai" "anna"
  assert_contains "$calls" "exec -T auditus-bob dotnet /app/CogiArt.Auditus.Api.dll --set-ai-key openai" "bob"
  assert_not_contains "$calls" "sk-new" "never an argument"
)

test_lock_ai_off_renders_false_and_restarts_only_that_instance() (
  with_two
  bash "$tool" lock-ai anna off > /dev/null 2>&1
  assert_contains "$(<"$AUDITUS_COMPANY_OPT/instances/anna.yaml")" 'ProviderSettingsLocked: "false"' "anna unlocked"
  assert_contains "$(<"$AUDITUS_COMPANY_OPT/instances/bob.yaml")" 'ProviderSettingsLocked: "true"' "bob stays locked"
  assert_contains "$(<"$STUB_CALLS")" "up -d auditus-anna" "only anna recreated"
)

test_reset_owner_accepts_only_the_native_switches() (
  with_two
  ! bash "$tool" reset-owner anna --force > /dev/null 2>&1 || assert_eq accepted refused "unknown switch"
  bash "$tool" reset-owner anna --confirm --clear-recipient > /dev/null 2>&1
  assert_contains "$(<"$STUB_CALLS")" "exec -T auditus-anna dotnet /app/CogiArt.Auditus.Api.dll --reset-owner --confirm --clear-recipient" "reset"
  assert_contains "$(<"$STUB_CALLS")" "restart auditus-anna" "restart after the reset"
)

test_a_reset_needs_its_last_line_and_exit_code_0() (
  with_two
  ! STUB_RESET_SILENT=1 bash "$tool" reset-owner anna --confirm > /dev/null 2>&1 || assert_eq accepted refused "exit 0 without the line"
  ! STUB_RESET_EXIT=1 bash "$tool" reset-owner anna --confirm > /dev/null 2>&1 || assert_eq accepted refused "the line with exit 1"
  assert_not_contains "$(<"$STUB_CALLS")" "restart auditus-anna" "no restart"
)

test_allow_writes_the_matcher_and_refuses_garbage() (
  with_two
  bash "$tool" allow 203.0.113.0/24 2001:db8::/48 > /dev/null 2>&1
  assert_contains "$(<"$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy")" $'\tremote_ip 203.0.113.0/24 2001:db8::/48\n' "allowlist"
  ! bash "$tool" allow 'x;import /etc/passwd' > /dev/null 2>&1 || assert_eq accepted refused "garbage"
  bash "$tool" allow --nobody > /dev/null 2>&1
  assert_eq "$(tail -n1 "$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy")" "@allowed not remote_ip 0.0.0.0/0 ::/0" "closed"
)

test_set_ai_key_passes_the_expected_endpoint_right_after_the_provider() (
  with_two
  printf 'sk-new\n' | bash "$tool" set-ai-key company-llm --endpoint https://llm.firma.ch/v1 bob > /dev/null 2>&1
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "exec -T auditus-bob dotnet /app/CogiArt.Auditus.Api.dll --set-ai-key company-llm --endpoint https://llm.firma.ch/v1" "endpoint after the provider"
  assert_not_contains "$calls" "auditus-anna dotnet" "only the named instance"
  assert_not_contains "$calls" "--endpoint=" "never the = form"
  assert_not_contains "$calls" "sk-new" "never an argument"
)

test_set_ai_key_refuses_a_bad_endpoint_an_unknown_instance_and_an_empty_key() (
  with_two
  ! printf 'sk-new\n' | bash "$tool" set-ai-key openai --endpoint 'not a url' anna > /dev/null 2>&1 || assert_eq accepted refused "bad endpoint"
  ! printf 'sk-new\n' | bash "$tool" set-ai-key openai --endpoint > /dev/null 2>&1 || assert_eq accepted refused "endpoint without value"
  ! printf 'sk-new\n' | bash "$tool" set-ai-key openai carl > /dev/null 2>&1 || assert_eq accepted refused "unknown instance"
  ! bash "$tool" set-ai-key openai anna < /dev/null > /dev/null 2>&1 || assert_eq accepted refused "empty key"
  assert_not_contains "$(<"$STUB_CALLS")" "--set-ai-key" "nothing reached a container"
)

test_allow_stops_when_the_own_networks_are_unknown() (
  with_two
  bash "$tool" allow 203.0.113.0/24 > /dev/null 2>&1
  local before; before="$(<"$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy")"
  ! STUB_NETWORK_INSPECT_FAILS=1 bash "$tool" allow --everyone > /dev/null 2>&1 || assert_eq accepted refused "everyone without own networks"
  ! STUB_NETWORK_INSPECT_FAILS=1 bash "$tool" allow 198.51.100.0/24 > /dev/null 2>&1 || assert_eq accepted refused "range without own networks"
  assert_eq "$(<"$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy")" "$before" "the list is unchanged"
)

test_allow_refuses_a_prefix_out_of_range() (
  with_two
  ! bash "$tool" allow 203.0.113.0/33 > /dev/null 2>&1 || assert_eq accepted refused "ipv4 /33"
  ! bash "$tool" allow 2001:db8::/129 > /dev/null 2>&1 || assert_eq accepted refused "ipv6 /129"
)

test_allow_keeps_the_previous_list_when_caddy_refuses_the_new_one() (
  with_two
  bash "$tool" allow 203.0.113.0/24 > /dev/null 2>&1
  ! STUB_CADDY_FAILS=1 bash "$tool" allow 198.51.100.0/24 > /dev/null 2>&1 || assert_eq accepted refused "caddy refused"
  assert_contains "$(<"$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy")" $'\tremote_ip 203.0.113.0/24\n' "previous list back"
  [[ ! -e "$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy.previous" ]] || assert_eq left removed "no copy left behind"
)

test_allow_falls_back_to_the_closed_list_when_there_was_none() (
  with_two
  rm -f "$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy"
  local out; out="$(STUB_CADDY_FAILS=1 bash "$tool" allow 198.51.100.0/24 2>&1)" && assert_eq accepted refused "caddy refused"
  assert_eq "$(tail -n1 "$AUDITUS_COMPANY_ETC/caddy/conf/allowlist.caddy")" "@allowed not remote_ip 0.0.0.0/0 ::/0" "closed list"
  assert_contains "$out" "closed list" "message names the closed list"
)

test_set_ai_key_all_reaches_every_instance_with_stdin_only
test_allow_refuses_a_prefix_out_of_range
test_allow_stops_when_the_own_networks_are_unknown
test_allow_keeps_the_previous_list_when_caddy_refuses_the_new_one
test_allow_falls_back_to_the_closed_list_when_there_was_none
test_set_ai_key_passes_the_expected_endpoint_right_after_the_provider
test_set_ai_key_refuses_a_bad_endpoint_an_unknown_instance_and_an_empty_key
test_lock_ai_off_renders_false_and_restarts_only_that_instance
test_reset_owner_accepts_only_the_native_switches
test_a_reset_needs_its_last_line_and_exit_code_0
test_allow_writes_the_matcher_and_refuses_garbage
finish

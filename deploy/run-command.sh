#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Runs one command of Auditus inside its transient unit (installed as /usr/local/lib/auditus/run-command.sh). systemd counts a service
# ended by SIGTERM, SIGINT or SIGHUP as a success, so systemd-run would answer 0 for a command that never finished. This shell stays
# between the two (no exec): when the unit is told to stop it ends with 143, whatever the command answers. It passes standard input,
# standard output and the exit code through and writes nothing itself. The units are also of Type=oneshot, where a signal is a failure
# too: that covers a stop before the trap below is set.
#
# Usage: run-command.sh <program> [<argument>...]

trap 'exit 143' HUP INT TERM
"$@"

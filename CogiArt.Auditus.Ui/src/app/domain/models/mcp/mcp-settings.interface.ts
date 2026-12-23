// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of the access for external AI tools as the API reports it.
 * @param enabled - The main switch; off by default
 * @param allowedByConfiguration - False when the installation's configuration forbids the access for good
 * @param internetMode - True when the installation runs in the internet mode, where the access from other computers follows later with its own sign-in
 * @param sameMachineOnly - True when the internet mode has the access on for programs on the same server only
 */
export interface McpSettings {
  readonly enabled: boolean;
  readonly allowedByConfiguration: boolean;
  readonly internetMode: boolean;
  readonly sameMachineOnly: boolean;
}

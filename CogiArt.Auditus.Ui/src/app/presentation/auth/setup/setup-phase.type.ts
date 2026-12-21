// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of the first setup: the silent check of the code from the setup link (internet mode and Windows installation), confirming
 * the server with the setup code (internet mode, only when the link brought no code or a wrong one; the Windows installation shows
 * there only the hint to open Auditus from the Start menu), the
 * password, the choice of the second way in (internet mode: passkey or authenticator app), the passkey or the authenticator, and the
 * recovery codes (internet mode).
 */
export type SetupPhase = 'checking' | 'server' | 'password' | 'choice' | 'passkey' | 'authenticator' | 'codes';

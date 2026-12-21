// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the owner gets the one-time setup code from, as GET /api/session names it: Server in the internet mode (the setup link of the
 * server), StartMenu in the local mode of the Windows installation (the Start menu entry "Auditus" opens the setup with the code).
 */
export type SetupCodeSource = 'Server' | 'StartMenu';

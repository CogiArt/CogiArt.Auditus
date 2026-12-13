// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface DevicePlatform {
  browser: string;
  os: string | null;
  arch: string | null;
}

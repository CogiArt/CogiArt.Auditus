// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface Pairing {
  auditusOrigin: string;
  deviceId: string;
  token: string;
  invalid: boolean;
}

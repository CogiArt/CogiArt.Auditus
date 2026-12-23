// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface BarReceiveTarget {
  readonly signedIn: boolean;
  readonly sessionKnown: boolean;
  /** A turn, a card action or a recording runs, a card waits, or the field holds something of the owner. */
  readonly occupied: boolean;
  readonly length: number;
  readonly maxLength: number;
}

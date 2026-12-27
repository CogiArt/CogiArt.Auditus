// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ConfirmDialogOptions {
  readonly titleKey: string;
  readonly message: string;
  readonly confirmKey: string;
  /** One line per value of the message, and long words such as addresses break. */
  readonly multiline?: boolean;
}

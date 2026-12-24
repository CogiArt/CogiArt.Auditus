// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The refusal of a protected change whose confirmation dialog the owner cancelled: the 403 itself, so every caller still reads it,
 * marked so that statusOf tells it apart and the text says that nothing was changed.
 * @param refusal - The 403 that asked for the confirmation
 */
import { HttpErrorResponse } from '@angular/common/http';

export class StepUpCancelledError extends HttpErrorResponse {
  constructor(refusal: HttpErrorResponse) {
    super({
      error: refusal.error,
      headers: refusal.headers,
      status: refusal.status,
      statusText: refusal.statusText,
      url: refusal.url ?? undefined,
    });
  }
}

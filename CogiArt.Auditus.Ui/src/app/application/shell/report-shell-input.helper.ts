// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets a part of the shell beside the router outlet report input a full reload would lose, for as long as it lives; call it in an
 * injection context. The report does not count while the router asks about leaving a page (PageLeaveCheckService).
 * @param input - True while something would be lost; read through signals only
 */
import { inject } from '@angular/core';
import { kcReportUnsavedInput } from '@cogiart/common/core';
import { PageLeaveCheckService } from './page-leave-check.service';

export function reportShellInput(input: () => boolean): void {
  const check = inject(PageLeaveCheckService);
  kcReportUnsavedInput({ input: () => !check.leaving() && input() });
}

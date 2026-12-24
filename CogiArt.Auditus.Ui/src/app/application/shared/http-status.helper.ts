// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two readings of a failed request: statusOf gives its HTTP status (0 when the API was not reachable or the error is not
 * an HTTP error; HANDLED_ON_RECOVERY_WAY when the recovery-way interceptor already told the owner; STEP_UP_CANCELLED when the owner
 * cancelled the confirmation dialog of a protected change; ACCESS_DATA_MOVED for a 409 that says the access data changed meanwhile, so
 * it is never read as the 409 a route documents for itself), isTransientStatus tells whether that status is only a passing disturbance.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { ProblemCode } from '../../domain/constants/problem-code.constants';
import { RecoveryWayHandledError } from '../../domain/errors/recovery-way-handled.error';
import { StepUpCancelledError } from './step-up-cancelled.error';

/**
 * True for a failure that says nothing about the request itself (API not reachable, timeout, overload, server error); 502
 * is excluded because the Microsoft sign-in routes use it for a final failure at Microsoft.
 * @param status - HTTP status, 0 when the API was not reachable
 */
export function isTransientStatus(status: number): boolean {
  return (
    status === HttpStatus.UNREACHABLE ||
    status === HttpStatus.REQUEST_TIMEOUT ||
    status === HttpStatus.TOO_MANY_REQUESTS ||
    (status >= HttpStatus.INTERNAL_SERVER_ERROR && status !== HttpStatus.BAD_GATEWAY)
  );
}

const isAccessDataMoved = (error: HttpErrorResponse): boolean =>
  error.status === HttpStatus.CONFLICT && (error.error as { code?: unknown } | null)?.code === ProblemCode.ACCESS_DATA_MOVED;

export function statusOf(error: unknown): number {
  if (error instanceof RecoveryWayHandledError) return HttpStatus.HANDLED_ON_RECOVERY_WAY;
  if (error instanceof StepUpCancelledError) return HttpStatus.STEP_UP_CANCELLED;
  if (!(error instanceof HttpErrorResponse)) return HttpStatus.UNREACHABLE;
  return isAccessDataMoved(error) ? HttpStatus.ACCESS_DATA_MOVED : error.status;
}

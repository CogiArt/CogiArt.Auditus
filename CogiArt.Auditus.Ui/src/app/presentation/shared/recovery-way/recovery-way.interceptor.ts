// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the two answers of the recovery way into one toast each (security review 2026-12-06): a 202 with effectiveUtc on a session route
 * (the change was only announced; it names the date from when it may be done) and a 403 with the restricted mark (a session signed in
 * with a recovery code may not do this at all; never the step-up dialog). Both then fail with RecoveryWayHandledError, so no caller
 * treats an announcement as done (a dialog would otherwise wait for recovery codes or show a success). Every other answer passes.
 * In a session of an emergency link the 403 says that it works again after the normal sign-in; in a session from the sign-in at another
 * app it says to sign in there again, because the recovery code was used there.
 */
import { HttpErrorResponse, HttpEvent, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { catchError, map, throwError } from 'rxjs';
import { LanguageService } from '@cogiart/common/language';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import {
  EMERGENCY_LINK_RESTRICTED_KEY,
  HOUSE_RESTRICTED_KEY,
  RECOVERY_RESTRICTED_HEADER,
  RECOVERY_RESTRICTED_VALUE,
  RECOVERY_WAY_ROUTE_PREFIX,
} from '../../../domain/constants/recovery-restriction.constants';
import { formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { pathWithoutQuery } from '../../../domain/helpers/api-url.helper';
import { AnnouncedChange } from '../../../domain/models/session/announced-change.interface';
import { SessionKindStateService } from '../../../application/session/session-kind-state.service';
import { ToastService } from '../../toast/toast.service';
import { RecoveryWayHandledError } from '../../../domain/errors/recovery-way-handled.error';

const ANNOUNCED_KEY = 'recovery-way.announced';
const RESTRICTED_KEY = 'recovery-way.restricted';

const announcedOf = (event: HttpEvent<unknown>, url: string): AnnouncedChange | null => {
  if (!(event instanceof HttpResponse) || event.status !== HttpStatus.ACCEPTED) return null;
  if (!pathWithoutQuery(url).startsWith(RECOVERY_WAY_ROUTE_PREFIX)) return null;
  const body = event.body as Partial<AnnouncedChange> | null;
  return typeof body?.effectiveUtc === 'string' ? { effectiveUtc: body.effectiveUtc } : null;
};

const isRestricted = (error: unknown): boolean =>
  error instanceof HttpErrorResponse &&
  error.status === HttpStatus.FORBIDDEN &&
  error.headers.get(RECOVERY_RESTRICTED_HEADER) === RECOVERY_RESTRICTED_VALUE;

export const recoveryWayInterceptor: HttpInterceptorFn = (request, next) => {
  const toast = inject(ToastService);
  const translate = inject(TranslateService);
  const language = inject(LanguageService).language;
  const session = inject(SessionKindStateService);
  return next(request).pipe(
    map((event) => {
      const announced = announcedOf(event, request.url);
      if (announced === null) return event;
      toast.showError(translate.instant(ANNOUNCED_KEY, { time: formatTimestamp(announced.effectiveUtc, language()) }));
      throw new RecoveryWayHandledError();
    }),
    catchError((error: unknown) => {
      if (!isRestricted(error)) return throwError(() => error);
      const key = session.houseSession() ? HOUSE_RESTRICTED_KEY : RESTRICTED_KEY;
      toast.showError(translate.instant(session.emergencyLinkSession() ? EMERGENCY_LINK_RESTRICTED_KEY : key));
      return throwError(() => new RecoveryWayHandledError());
    }),
  );
};

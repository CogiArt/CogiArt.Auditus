// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Ausgeblendete Absender" of the section "Konten": the rules of the sender blocklist for mail, newest first.
 * addBySender, update and remove send one write each and return whether it worked (with how many narrower rules a stored rule
 * took over), or the i18n keys of the refusal (the twin rule or an invalid sender at the field for a 400, the covering rule, "no
 * longer exists" for a 404, the recovery-code session for a 403), or that the session ended (no text then). A write that worked
 * reloads the list, and so does a 404, so a stale rule disappears; any other refusal reloads nothing. A rule made from a note goes
 * through SenderBlockAddService. Provided by the card, so the data ends with it.
 * @param rules - The rules; null before the first answer
 * @param loading - True while the list loads
 * @param errorKey - i18n key of the error text of the last load; null when it worked
 * @param id - The id of a rule
 * @param request - The new word in the subject (null removes it), or the typed-in sender with its word and whole-domain choice
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SenderBlockErrorKeys } from '../../domain/constants/sender-block-error-keys.constants';
import { senderBlockFailure, senderBlockSaved } from '../../domain/helpers/sender-block-failure.helper';
import { SenderBlockOwnerRuleRequest } from '../../domain/models/sender-block/sender-block-owner-rule-request.interface';
import { SenderBlockRule } from '../../domain/models/sender-block/sender-block-rule.interface';
import { SenderBlockSubjectRequest } from '../../domain/models/sender-block/sender-block-subject-request.interface';
import { SenderBlockWriteResult } from '../../domain/models/sender-block/sender-block-write-result.interface';
import { DataSenderBlockRulesService } from '../../infrastructure/api/data-sender-block-rules.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';

@Injectable()
export class SenderBlockRulesPageService {
  private readonly api = inject(DataSenderBlockRulesService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly resource = new LoadedResource<readonly SenderBlockRule[] | null>(() => this.api.list(), null, this.destroyRef);

  readonly rules = this.resource.value;
  readonly loading = this.resource.loading;
  readonly errorKey = this.resource.errorKey;

  load(): void {
    this.resource.load();
  }

  addBySender(request: SenderBlockOwnerRuleRequest): Observable<SenderBlockWriteResult> {
    return this.write(this.api.addBySender(request));
  }

  update(id: string, request: SenderBlockSubjectRequest): Observable<SenderBlockWriteResult> {
    return this.write(this.api.update(id, request));
  }

  remove(id: string): Observable<SenderBlockWriteResult> {
    return this.write(this.api.remove(id));
  }

  private write(request: Observable<unknown>): Observable<SenderBlockWriteResult> {
    return request.pipe(
      tap(() => this.load()),
      map((saved) => senderBlockSaved(saved)),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (status === HttpStatus.NOT_FOUND) this.load();
        return of(senderBlockFailure(status, error instanceof HttpErrorResponse ? error.error : null, SenderBlockErrorKeys.RULE_NOT_FOUND));
      }),
    );
  }
}

// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the hidden senders (the sender blocklist for mail): read the rules, make one from a mail note or from a typed-in
 * sender, change the word in the subject of one and delete one. A stored rule answers with how many narrower rules it took over.
 * Every write is sent once, with no retry; the request-guard header comes from the interceptor.
 * @param body - The note the rule is made from, or the typed-in sender (each with the optional word in the subject and the
 * whole-domain choice), or the new word
 * @param id - The id of a rule
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, senderBlockRuleUrl } from '../../domain/constants/api-routes.constants';
import { SenderBlockRule } from '../../domain/models/sender-block/sender-block-rule.interface';
import { SenderBlockOwnerRuleRequest } from '../../domain/models/sender-block/sender-block-owner-rule-request.interface';
import { SenderBlockRuleRequest } from '../../domain/models/sender-block/sender-block-rule-request.interface';
import { SenderBlockSaved } from '../../domain/models/sender-block/sender-block-saved.interface';
import { SenderBlockSubjectRequest } from '../../domain/models/sender-block/sender-block-subject-request.interface';

@Injectable({ providedIn: 'root' })
export class DataSenderBlockRulesService {
  private readonly http = inject(HttpClient);

  list(): Observable<readonly SenderBlockRule[]> {
    return this.http.get<readonly SenderBlockRule[]>(ApiRoutes.SENDER_BLOCK_RULES);
  }

  add(body: SenderBlockRuleRequest): Observable<SenderBlockSaved> {
    return this.http.post<SenderBlockSaved>(ApiRoutes.SENDER_BLOCK_RULES, body);
  }

  addBySender(body: SenderBlockOwnerRuleRequest): Observable<SenderBlockSaved> {
    return this.http.post<SenderBlockSaved>(ApiRoutes.SENDER_BLOCK_RULES_BY_SENDER, body);
  }

  update(id: string, body: SenderBlockSubjectRequest): Observable<SenderBlockSaved> {
    return this.http.put<SenderBlockSaved>(senderBlockRuleUrl(id), body);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(senderBlockRuleUrl(id));
  }
}

// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The parameters of the refusal "already covered": the covering rule as one short text (its sender, "ganze Domain" for a domain and
 * the word in the subject when it has one), read from the translations of the current language. No covering rule gives an empty text.
 * @param rule - The stored rule that already covers the refused one; null when the API named none
 * @param translate - Reads the texts of the current language
 */
import { TranslateService } from '@ngx-translate/core';
import { SENDER_BLOCK_DOMAIN_SCOPE } from '../../../domain/constants/sender-block.constants';
import { SenderBlockCoveringRule } from '../../../domain/models/sender-block/sender-block-covering-rule.interface';

const COVERING_KEYS = {
  address: 'settings.sender-block.covering.address',
  addressSubject: 'settings.sender-block.covering.address-subject',
  domain: 'settings.sender-block.covering.domain',
  domainSubject: 'settings.sender-block.covering.domain-subject',
} as const;

export function coveringRuleParams(rule: SenderBlockCoveringRule | null, translate: TranslateService): { readonly rule: string } {
  if (rule === null) return { rule: '' };
  const domain = rule.scope === SENDER_BLOCK_DOMAIN_SCOPE;
  const phrase = rule.subjectPhrase;
  const key = phrase ? (domain ? COVERING_KEYS.domainSubject : COVERING_KEYS.addressSubject) : domain ? COVERING_KEYS.domain : COVERING_KEYS.address;
  return { rule: translate.instant(key, { sender: rule.sender, phrase: phrase ?? '' }) };
}

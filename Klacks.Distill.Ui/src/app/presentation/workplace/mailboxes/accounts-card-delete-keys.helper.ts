// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The title and message keys of the question before an account is deleted, by its kind: each kind says what is deleted only in
 * Distill and what stays at the service (a channel plugin account: nothing is deleted at the channel, the plugin stays installed); a
 * kind this UI does not know gets a neutral question.
 * @param account - The account to delete
 */
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MAIL_KIND, MASTODON_KIND, MISSKEY_KIND, PLUGIN_KIND, SLACK_KIND, TELEGRAM_KIND } from '../../../domain/constants/source-kinds.constants';
import { isLinkedDeviceKind } from '../../../domain/helpers/linked-device-network.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';

const DELETE_KEYS: Readonly<Partial<Record<SourceKind, readonly [string, string]>>> = {
  [MAIL_KIND]: ['mailboxes.delete.title', 'mailboxes.delete.message'],
  [SLACK_KIND]: ['mailboxes.delete.title-slack', 'mailboxes.delete.message-slack'],
  [MASTODON_KIND]: ['mailboxes.delete.title-mastodon', 'mailboxes.delete.message-mastodon'],
  [DISCOURSE_KIND]: ['mailboxes.delete.title-discourse', 'mailboxes.delete.message-discourse'],
  [MISSKEY_KIND]: ['mailboxes.delete.title-misskey', 'mailboxes.delete.message-misskey'],
  [HACKER_NEWS_KIND]: ['mailboxes.delete.title-hacker-news', 'mailboxes.delete.message-hacker-news'],
  [TELEGRAM_KIND]: ['mailboxes.delete.title-telegram', 'mailboxes.delete.message-telegram'],
  [PLUGIN_KIND]: ['mailboxes.delete.title-plugin', 'mailboxes.delete.message-plugin'],
};
const LINKED_DEVICE_DELETE_KEYS: readonly [string, string] = ['mailboxes.delete.title-linked-device', 'mailboxes.delete.message-linked-device'];
const UNKNOWN_DELETE_KEYS: readonly [string, string] = ['mailboxes.delete.confirm', 'mailboxes.delete.message-unknown'];

export function accountDeleteKeys(account: SourceAccountSummary): readonly [string, string] {
  if (isLinkedDeviceKind(account.kind)) return LINKED_DEVICE_DELETE_KEYS;
  return (Object.hasOwn(DELETE_KEYS, account.kind) ? DELETE_KEYS[account.kind] : undefined) ?? UNKNOWN_DELETE_KEYS;
}

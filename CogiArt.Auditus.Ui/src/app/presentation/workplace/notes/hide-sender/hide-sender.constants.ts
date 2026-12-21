// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faEyeSlash } from '@fortawesome/free-solid-svg-icons';
import { SENDER_BLOCK_MERGED_KEY } from '../../../../domain/constants/sender-block.constants';
import { ServiceAuthenticity } from '../../../../domain/models/notes/service-authenticity.type';

export const HIDE_SENDER_DIALOG_TITLE_ID = 'hide-sender-title';
export const HIDE_SENDER_ICON = faEyeSlash;
export const SERVICE_VERIFIED: ServiceAuthenticity = 'Verified';
export const HIDE_SENDER_DONE_TOAST_KEY = 'notes.hide-sender.done';
export const HIDE_SENDER_MARKED_DONE_TOAST_KEY = 'notes.hide-sender.done-marked';
export const HIDE_SENDER_MERGED_TOAST_KEY = SENDER_BLOCK_MERGED_KEY;

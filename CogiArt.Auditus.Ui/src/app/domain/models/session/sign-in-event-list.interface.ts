// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One page of the sign-in log with the newest events that matter, which are not paged. An API that does not answer them leaves
 * `important` out.
 */
import { PagedList } from '../shared/paged-list.interface';
import { SignInEvent } from './sign-in-event.interface';

export interface SignInEventList extends PagedList<SignInEvent> {
  readonly important?: readonly SignInEvent[];
}

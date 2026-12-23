// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The rules of a text another app's bar hands over to the assistant's one-line field, without DOM or network.
 * singleLineRuns replaces line breaks by a space, because a one-line input would drop them and glue the words together.
 * foreignRuns marks every run as Foreign, for a text that is not proven to come from this computer.
 * holdsForeignText says that a part of the text was not typed or dictated by the person, so it is never sent without them and never
 * confirms an action card.
 * receiveRefusal says why the bar cannot take the text now, or null.
 * @param runs - Ordered runs of the handed-over text
 * @param target - What the bar knows about itself at the moment of the question
 */
import { KcBarOrigin, KcBarRun, KcHandOverRefusal } from '@cogiart/common/bar';
import { BarReceiveTarget } from './bar-receive-target.interface';

const LINE_BREAK = /\r\n|\r|\n|\u2028|\u2029/g;
const SPACE = ' ';

export function singleLineRuns(runs: readonly KcBarRun[]): KcBarRun[] {
  return runs.map((run) => ({ origin: run.origin, text: run.text.replace(LINE_BREAK, SPACE) }));
}

export function foreignRuns(runs: readonly KcBarRun[]): KcBarRun[] {
  return runs.map((run) => ({ origin: KcBarOrigin.FOREIGN, text: run.text }));
}

export function holdsForeignText(runs: readonly KcBarRun[]): boolean {
  return runs.some((run) => run.origin !== KcBarOrigin.TYPED && run.origin !== KcBarOrigin.DICTATED);
}

export function receiveRefusal(target: BarReceiveTarget): KcHandOverRefusal | null {
  if (!target.signedIn) return target.sessionKnown ? 'signed-out' : 'not-ready';
  if (target.occupied) return 'busy';
  if (target.length > target.maxLength) return 'too-long';
  return target.ready ? null : 'not-ready';
}

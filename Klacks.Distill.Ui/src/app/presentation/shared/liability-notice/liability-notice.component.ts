// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The liability and warranty notice of Distill, in the words of the website imprint: no warranty under AGPL-3.0-only sections 15
 * and 16 as far as the law allows, AI notes can be wrong, no guarantee that every message is captured, the original stays the
 * source, backups are the owner's job. Purely informational: nothing to accept. The host page gives the heading, so the same text
 * stands in the first setup and on the imprint page.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-liability-notice',
  imports: [TranslateModule],
  templateUrl: './liability-notice.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LiabilityNoticeComponent {}

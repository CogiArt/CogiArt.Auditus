// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "External AI tools (MCP)" of the settings page, built like Dictor's: Auditus' main switch (off by default; saved at once, taken
 * back when the API refuses; disabled when the installation's configuration forbids the access or the installation runs in the
 * internet mode, each with its note), the token card of CogiArt.Common (what a connected tool can do and who receives the data, the
 * scopes masked and unmasked, the second only after an explicit confirmation, create a token and see it once, the list with calls in
 * 30 days and revoke, connection examples with a placeholder) and Auditus' own instructions to connect a tool. The token card appears
 * once the switch is read (or its read failed) and is left out in the internet mode, because the access waits for its own sign-in there,
 * unless that mode has the access on for programs on the same server; the switch then works, a note says who can connect, and the token
 * card gets the page's public address (the one such a program calls). The token itself never passes through Auditus'
 * code. The card provides the token card's address (KC_MCP_PUBLIC_BASE_URL: in the local mode the fixed local address tools connect to,
 * not the page's origin), so the library's MCP entry stays out of the first bundle. A token needs a fresh sign-in; the fresh sign-in interceptor asks for it and repeats the request.
 * @param busy - A save of the switch is running
 * @param errorKey - i18n key of the refusal of the last switch save; null when there is none
 */
import { injectOwnOrigin } from '../../shared/own-page-only/own-origin.helper';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { KC_MCP_PUBLIC_BASE_URL, KcMcpTokenCardComponent } from '@cogiart/common/mcp';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { McpSettingsPageService } from '../../../application/mcp/mcp-settings-page.service';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { McpErrorKeys } from '../../../domain/constants/mcp-error-keys.constants';
import { MCP_PUBLIC_BASE_URL } from '../../../domain/constants/mcp.constants';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { McpConnectInstructionsComponent } from './mcp-connect-instructions.component';
import { MCP_ICONS } from './mcp-icons.constants';

@Component({
  selector: 'app-mcp-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, KcMcpTokenCardComponent, McpConnectInstructionsComponent, ExplanationComponent],
  providers: [
    McpSettingsPageService,
    {
      provide: KC_MCP_PUBLIC_BASE_URL,
      useFactory: (): string =>
        inject(McpSettingsPageService).settings()?.sameMachineOnly ? injectOwnOrigin() ?? '' : MCP_PUBLIC_BASE_URL,
    },
  ],
  templateUrl: './mcp-settings-card.component.html',
  styleUrl: './mcp-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class McpSettingsCardComponent implements OnInit {
  protected readonly page = inject(McpSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly icons = MCP_ICONS;
  protected readonly forbiddenKey = McpErrorKeys.DISABLED_BY_CONFIGURATION;
  protected readonly internetModeKey = McpErrorKeys.INTERNET_MODE;

  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.page.load();
  }

  protected onSwitch(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.enabled ?? input.checked;
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .setEnabled(input.checked)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.errorKey.set(result.errorKey);
          input.checked = stored.enabled;
          return;
        }
        this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      });
  }
}

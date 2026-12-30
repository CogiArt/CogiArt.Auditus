// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Einstellungen", laid out as the shared sections of the CogiArt.Common library (kc-app-sections). The section of all
 * apps holds the AI (providers, models, general) and the speech recognition (name list, voice and the test of the microphone, the
 * four cards of CogiArt.Common, worded by Auditus' language files). The section "Auditus" holds the accounts (mailboxes, Slack,
 * Telegram) with the hidden senders, the approved private destinations, the channel plugins and the closed block "Advanced" (an own
 * Microsoft application id), the pass (automatic reading, the start briefing and the log of changes), the notifications, the external AI tools (MCP)
 * and the channel vault. Theme and language stay on the profile page. Each group has a header that opens and closes it (all open
 * when the page opens; a closed group stays in the page, only hidden, so its data and open dialogs are not lost), and two icon
 * commands next to the title open or close all at once.
 * A link with the fragment "accounts", "speech", "notifications" or "ai" (the bell links a used-up budget there) opens that group
 * and scrolls to its card, and keeps it in place while the cards above load (SettingsScrollKeeper).
 * When the start greeting leads the owner to a first step (FirstStepGuideService), the page also does this for the target of the
 * guide, even when it is already open at that fragment, and once the AI and the accounts have their first answer it highlights the
 * card of the target control for a few seconds (no pulse with reduced motion) and focuses that control; without the control it
 * focuses the section itself, so the focus never falls back to the page. A plain link with a fragment gets no highlight and no focus.
 * @param open - Which groups are open
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, inject, Injector, afterNextRender, signal, untracked, OnInit } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import {
  SpeechGlossaryCardComponent,
  SpeechMicrophoneTestCardComponent,
  SpeechSettingsCardComponent,
} from '@cogiart/common/speech';
import { KcShellRoleNames } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcAppSectionsComponent, KcHouseNavService } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import {
  SETTINGS_ACCOUNTS_FRAGMENT,
  SETTINGS_AI_FRAGMENT,
  SETTINGS_MCP_SECTION_ID,
  SETTINGS_RUN_SECTION_ID,
  SETTINGS_VAULT_SECTION_ID,
  SETTINGS_NOTIFICATIONS_FRAGMENT,
  SETTINGS_SPEECH_FRAGMENT,
} from '../../../domain/constants/app-paths.constants';
import { OwnPageOnlyDirective } from '../../shared/own-page-only/own-page-only.directive';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { SettingsSectionHeaderComponent } from '../../shared/settings-section-header/settings-section-header.component';
import { AiSettingsComponent } from '../ai-settings/ai-settings.component';
import { ChangeLogCardComponent } from '../change-log/change-log-card.component';
import { BriefingSettingsCardComponent } from '../ai-settings/briefing-settings-card/briefing-settings-card.component';
import { PollingSettingsCardComponent } from '../ai-settings/polling-settings-card/polling-settings-card.component';
import { AccountsCardComponent } from '../mailboxes/accounts-card.component';
import { ChannelPluginsCardComponent } from '../channel-plugins/channel-plugins-card.component';
import { MicrosoftAdvancedComponent } from '../mailboxes/microsoft-advanced/microsoft-advanced.component';
import { McpSettingsCardComponent } from '../mcp/mcp-settings-card.component';
import { OwnerNotificationSettingsCardComponent } from '../owner-notifications/owner-notification-settings-card.component';
import { PrivateDestinationsCardComponent } from '../private-destinations/private-destinations-card.component';
import { SenderBlockCardComponent } from '../sender-block/sender-block-card.component';
import { VaultSettingsCardComponent } from '../vault/vault-settings-card.component';
import { AuditusSpeechVoiceCardComponent } from './speech-voice-card/speech-voice-card.component';
import {
  SETTINGS_GUIDE_CARD_SELECTOR,
  SETTINGS_GUIDE_FALLBACK_TABINDEX,
  SETTINGS_GUIDE_FOCUS_SELECTORS,
  SETTINGS_GUIDE_HIGHLIGHT_CLASS,
  SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY,
  SETTINGS_GUIDE_HIGHLIGHT_MS,
  SETTINGS_GUIDE_MS_UNIT,
  SETTINGS_GUIDE_TABINDEX_ATTRIBUTE,
} from './settings-guide.constants';
import { FOLD_ALL_EVENT, SETTINGS_OWN_PAGE_PATHS } from './settings-frame.constants';
import { SETTINGS_COMMAND_ICONS } from './settings-icons.constants';
import { SettingsScrollKeeper } from './settings-scroll-keeper';
import { SettingsSection } from './settings-section.type';

const LOADING_SECTION_COUNT = 2;

@Component({
  selector: 'app-settings',
  imports: [
    TranslateModule,
    PollingSettingsCardComponent,
    BriefingSettingsCardComponent,
    ChangeLogCardComponent,
    FaIconComponent,
    IconCommandDirective,
    SettingsSectionHeaderComponent,
    AuditusSpeechVoiceCardComponent,
    KcAppSectionsComponent,
    OwnPageOnlyDirective,
    NgTemplateOutlet,
    AiSettingsComponent,
    AccountsCardComponent,
    MicrosoftAdvancedComponent,
    SenderBlockCardComponent,
    PrivateDestinationsCardComponent,
    ChannelPluginsCardComponent,
    SpeechSettingsCardComponent,
    SpeechGlossaryCardComponent,
    SpeechMicrophoneTestCardComponent,
    OwnerNotificationSettingsCardComponent,
    McpSettingsCardComponent,
    VaultSettingsCardComponent,
  ],
  templateUrl: './settings.component.html',
  styleUrl: './settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly guide = inject(FirstStepGuideService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private keeper: SettingsScrollKeeper | null = null;

  protected readonly role = KcShellRoleNames.LISTEN;
  /** Inside a page of several apps that page shows the title and folds all sections; writing what gives access is left to Auditus' own page. */
  protected readonly framed = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  protected readonly ownPage = SETTINGS_OWN_PAGE_PATHS;
  protected readonly reads = signal(0);
  /** Inside a house the frame shows only Auditus' own part, so what stands under "General" without one moves into it. */
  protected readonly inHouse = inject(KcHouseNavService).shared;
  protected readonly accountsFragment = SETTINGS_ACCOUNTS_FRAGMENT;
  protected readonly speechFragment = SETTINGS_SPEECH_FRAGMENT;
  protected readonly aiFragment = SETTINGS_AI_FRAGMENT;
  protected readonly notificationsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;
  protected readonly icons = SETTINGS_COMMAND_ICONS;
  private readonly answered = new Set<SettingsSection>();
  private scrollAgainWhenAnswered = false;
  private scrollTarget = SETTINGS_ACCOUNTS_FRAGMENT;
  private guideTarget: string | null = null;
  private highlightTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly open = signal<Readonly<Record<SettingsSection, boolean>>>({ ai: true, speech: true, accounts: true, run: true, notifications: true, mcp: true, vault: true });

  constructor() {
    this.followFoldAll();
    effect(() => {
      const target = this.guide.target();
      if (target === null) return;
      untracked(() => {
        this.guide.clear();
        this.guideTarget = target;
        this.revealFragment(target);
      });
    });
    this.destroyRef.onDestroy(() => {
      this.keeper?.stop();
      if (this.highlightTimer !== null) clearTimeout(this.highlightTimer);
    });
  }

  ngOnInit(): void {
    this.route.fragment.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((fragment) => this.revealFragment(fragment));
  }

  protected readAgain(): void {
    this.reads.update((count) => count + 1);
  }

  /** The page around several apps opens and closes all sections by an event at the document; a page out of sight stays as it is. */
  private followFoldAll(): void {
    const foldAll = (event: Event): void => {
      const open: unknown = (event as CustomEvent<{ open?: unknown } | null>).detail?.open;
      if (typeof open === 'boolean' && this.host.nativeElement.closest('[hidden]') === null) this.setAll(open);
    };
    document.addEventListener(FOLD_ALL_EVENT, foldAll);
    this.destroyRef.onDestroy(() => document.removeEventListener(FOLD_ALL_EVENT, foldAll));
  }

  protected isOpen(section: SettingsSection): boolean {
    return this.open()[section];
  }

  protected toggle(section: SettingsSection): void {
    this.open.update((state) => ({ ...state, [section]: !state[section] }));
  }

  protected setAll(open: boolean): void {
    this.open.set({ ai: open, speech: open, accounts: open, run: open, notifications: open, mcp: open, vault: open });
  }

  protected onLoaded(section: SettingsSection): void {
    this.answered.add(section);
    if (this.scrollAgainWhenAnswered && this.answered.size === LOADING_SECTION_COUNT) {
      this.scrollAgainWhenAnswered = false;
      this.scrollToTarget();
    }
  }

  private revealFragment(fragment: string | null): void {
    if (fragment === SETTINGS_RUN_SECTION_ID) this.reveal('run', fragment);
    if (fragment === SETTINGS_MCP_SECTION_ID) this.reveal('mcp', fragment);
    if (fragment === SETTINGS_VAULT_SECTION_ID) this.reveal('vault', fragment);
    if (fragment === SETTINGS_ACCOUNTS_FRAGMENT) this.reveal('accounts', fragment);
    if (fragment === SETTINGS_SPEECH_FRAGMENT) this.reveal('speech', fragment);
    if (fragment === SETTINGS_NOTIFICATIONS_FRAGMENT) this.reveal('notifications', fragment);
    if (fragment === SETTINGS_AI_FRAGMENT) this.reveal('ai', fragment);
  }

  private reveal(section: SettingsSection, fragment: string): void {
    this.open.update((state) => ({ ...state, [section]: true }));
    this.scrollTarget = fragment;
    this.scrollAgainWhenAnswered = this.answered.size < LOADING_SECTION_COUNT;
    this.scrollToTarget();
    this.keepInPlace();
  }

  private keepInPlace(): void {
    this.keeper?.stop();
    afterNextRender(
      () => {
        const content = this.host.nativeElement.firstElementChild;
        if (!(content instanceof HTMLElement)) return;
        this.keeper = new SettingsScrollKeeper(content, () => document.getElementById(this.scrollTarget)?.scrollIntoView({ block: 'start' }));
        this.keeper.start();
      },
      { injector: this.injector },
    );
  }

  private scrollToTarget(): void {
    afterNextRender(
      () => {
        document.getElementById(this.scrollTarget)?.scrollIntoView({ block: 'start' });
        this.showGuideTarget();
      },
      { injector: this.injector },
    );
  }

  private showGuideTarget(): void {
    const fragment = this.guideTarget;
    if (fragment === null || this.scrollAgainWhenAnswered) return;
    this.guideTarget = null;
    const section = document.getElementById(fragment);
    if (section === null) return;
    const selector = SETTINGS_GUIDE_FOCUS_SELECTORS[fragment];
    const control = selector === undefined ? null : section.querySelector<HTMLElement>(selector);
    if (control === null) {
      if (!section.hasAttribute(SETTINGS_GUIDE_TABINDEX_ATTRIBUTE)) section.setAttribute(SETTINGS_GUIDE_TABINDEX_ATTRIBUTE, SETTINGS_GUIDE_FALLBACK_TABINDEX);
      section.focus({ preventScroll: true });
      return;
    }
    this.highlight(control.closest<HTMLElement>(SETTINGS_GUIDE_CARD_SELECTOR) ?? control);
    control.focus({ preventScroll: true });
  }

  private highlight(card: HTMLElement): void {
    if (this.highlightTimer !== null) clearTimeout(this.highlightTimer);
    card.style.setProperty(SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY, `${SETTINGS_GUIDE_HIGHLIGHT_MS}${SETTINGS_GUIDE_MS_UNIT}`);
    card.classList.add(SETTINGS_GUIDE_HIGHLIGHT_CLASS);
    this.highlightTimer = setTimeout(() => {
      card.classList.remove(SETTINGS_GUIDE_HIGHLIGHT_CLASS);
      card.style.removeProperty(SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY);
      this.highlightTimer = null;
    }, SETTINGS_GUIDE_HIGHLIGHT_MS);
  }
}

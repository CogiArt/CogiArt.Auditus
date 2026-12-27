// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input bar /bar of the client shell (Ianus): a window of its own, about 72 px high, outside the page frame, on the shared bar
 * frame of CogiArt.Common with the listen role. It owns the assistant turn of all windows (AssistantTurnPublisherService publishes
 * it to the panel and the text window and carries out their commands). The field, dictation, "insert original" and send are
 * AssistantBarInput, like in the bar of the pages. It reports ready at once (the shell keeps it hidden until then), sends the shell
 * a signal with a fresh random id for every question (the shell then shows the panel), and asks the shell to fold, move, hide or
 * show the panel and open the text window. When the assistant asks to open the add dialog of a channel or the setup guide, the
 * settings open in the text window. The hint that the local speech service does not answer opens the settings the same way.
 * Without a session it shows a sign-in row; in a client window it never navigates its own route and asks the shell for the sign-in
 * page. An ordinary browser has no shell: there the command opens the sign-in page itself. It asks for no start greeting and no setup guide:
 * the shell loads it hidden, so nothing that counts as seen may happen here. A hidden window ends a recording (CogiArt.Common);
 * the typed text stays. Every hiding stops speech, so no microphone stays open for an interruption in a window the owner does not
 * see. While the shell loads the pages again on fold (SHELL_RELOADS_ON_FOLD), Escape and the fold button never fold as long as
 * dictation or an answer runs, a card waits or text is in the field: Escape then only hides a shown panel (never the shell's
 * escape signal, which folds when no panel is visible), and the bar says why. Folds the shell does itself cannot be prevented here.
 * When the session ends the bar empties itself and closes the panel.
 * With a client shell of contract 2 the bar recognises which app the typed or dictated text is meant for (BarRoleController): only the
 * role icon and the colour follow while typing, Enter hands the text over to that app, a click on the icon moves it to the next one at
 * once, or switches without it while the field is empty or the shell does not allow the text to travel. The text stays in the field until
 * the other bar took it. The bar also takes text from the other apps (KcHandOverTargetService): it refuses while signed out, while a
 * turn, a card action or a recording runs, while a card waits, while the field holds text and, for a text it would send, while the
 * default AI model is known to be unusable (read on sign-in, on focus and after such a refusal); it sends at once only words proven to be
 * typed or dictated on this computer, else it only puts them into the field. When the session ended between check and commit the text
 * is dropped. Taken-over text never confirms a card (AssistantBarInput).
 * @param signedIn - The server says this browser has a session
 * @param conversationShown - What the bar last asked for or caused: the panel is shown
 * @param canFold - No recording or recognition runs
 * @param foldRefusal - i18n key of why the last Escape or fold did nothing; null once nothing would be lost any more
 */
import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  afterRenderEffect,
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  Injector,
  OnInit,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import {
  KcBarComponent,
  KcBarDictation,
  KcBarFieldActionsDirective,
  KcBarFieldDirective,
  KcBarReplaceDirective,
  KcBarRoleName,
  KcBarStatusDirective,
  KcBarSubmission,
  KcBarTextChange,
  KcHandOver,
  KcHandOverRefusal,
  KcHandOverResults,
  KcHandOverService,
  KcHandOverTargetService,
} from '@cogiart/common/bar';
import { KC_SPEECH_SETTINGS_OPENER, KcShellHandOverModeName } from '@cogiart/common/core';
import { SpeechInputController } from '@cogiart/common/speech/input/speech-input.controller';
import { SpeechSettingsRevisionService } from '@cogiart/common/speech/settings/speech-settings-revision.service';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../application/ai-settings/note-writing-readiness.service';
import { AssistantPanelService } from '../../application/assistant/assistant-panel.service';
import { AssistantSpeechService } from '../../application/assistant/assistant-speech.service';
import { AssistantTurnPublisherService } from '../../application/assistant/assistant-turn-publisher.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { SessionService } from '../../application/session/session.service';
import { SettingsFollowerService } from '../../application/shell/settings-follower.service';
import { SHELL_RELOADS_ON_FOLD } from '../../application/shell/shell-reloads-on-fold.token';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { ShellWindowService } from '../../application/shell/shell-window.service';
import { LOGIN_URL } from '../../domain/constants/app-paths.constants';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../domain/constants/assistant.constants';
import { IconCommandDirective } from '../shared/icon-command/icon-command.directive';
import { AssistantBarInput } from '../surface/assistant-bar/assistant-bar-input.service';
import { foreignRuns, holdsForeignText, receiveRefusal, singleLineRuns } from './bar-hand-over.helper';
import { BAR_ICONS } from './bar-icons.constants';
import { BarRoleController } from './bar-role.controller';

const BAR_PAGE_CLASS = 'auditus-bar-page';
const MODE_SEND: KcShellHandOverModeName = 'send';
const CHECK_FIRST_KEY = 'bar.handover-check-first';

const barSpeechSettingsOpener = (): (() => void) => {
  const shell = inject(ShellSignalService);
  return () => shell.openSettings();
};

@Component({
  selector: 'app-bar',
  imports: [
    TranslateModule,
    FaIconComponent,
    IconCommandDirective,
    KcBarComponent,
    KcBarFieldDirective,
    KcBarFieldActionsDirective,
    KcBarReplaceDirective,
    KcBarStatusDirective,
  ],
  providers: [BarRoleController, NoteWritingReadinessService, SpeechInputController, AssistantBarInput, { provide: KC_SPEECH_SETTINGS_OPENER, useFactory: barSpeechSettingsOpener }],
  templateUrl: './bar.component.html',
  styleUrl: './bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:focus)': 'onFocus()', '(document:visibilitychange)': 'onVisibility()' },
})
export class BarComponent implements OnInit {
  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly mic = inject(SpeechInputController);
  protected readonly input = inject(AssistantBarInput);
  private readonly publisher = inject(AssistantTurnPublisherService);
  private readonly session = inject(SessionService);
  private readonly shell = inject(ShellSignalService);
  private readonly shellWindow = inject(ShellWindowService);
  private readonly router = inject(Router);
  private readonly panel = inject(AssistantPanelService);
  private readonly settings = inject(SettingsFollowerService);
  private readonly reloadsOnFold = inject(SHELL_RELOADS_ON_FOLD);
  private readonly destroyRef = inject(DestroyRef);
  private readonly settingsRevision = inject(SpeechSettingsRevisionService).revision;
  private readonly document = inject(DOCUMENT);
  private readonly handOver = inject(KcHandOverService);
  private readonly handOverTarget = inject(KcHandOverTargetService);
  private readonly changes = inject(ChangeDetectorRef);
  private readonly injector = inject(Injector);
  protected readonly roles = inject(BarRoleController);
  private readonly model = inject(NoteWritingReadinessService);
  private readonly field = viewChild(KcBarFieldDirective);
  private readonly frame = viewChild.required<KcBarComponent>('bar');
  private readonly handOverNotice = signal<string | null>(null);
  private readonly announcedRuns = signal(0);
  private readonly hidden = signal(false);
  private readonly foldRefused = signal(false);
  private readonly lostByFold = computed(() => {
    if (!this.reloadsOnFold) return null;
    if (this.mic.phase() !== 'idle') return 'bar.stays-open.dictation';
    if (this.turns.running() || this.turns.actionBusy()) return 'bar.stays-open.answer';
    if (this.cardWaits()) return 'bar.stays-open.card';
    return this.input.text().trim() === '' ? null : 'bar.stays-open.text';
  });

  protected readonly icons = BAR_ICONS;
  protected readonly maxChars = ASSISTANT_MESSAGE_MAX_CHARS;
  protected readonly conversationShown = signal(false);
  protected readonly signedIn = computed(() => this.session.state() === 'SignedIn');
  protected readonly unreachable = computed(() => this.session.state() === null && this.session.checkFailed());
  protected readonly signInNeeded = computed(() => this.session.state() !== null && !this.signedIn());
  protected readonly loading = computed(() => this.session.state() === null && !this.session.checkFailed());
  protected readonly canSend = computed(() => this.signedIn() && !this.handOver.pending() && this.input.canSend());
  private readonly cardWaits = computed(() => this.turns.messages().some((line) => line.action?.state === 'pending'));
  private readonly turnOpen = computed(() => this.turns.running() || this.turns.actionBusy() || this.cardWaits());
  protected readonly roleSwitchable = computed(() => {
    if (this.handOver.pending() || this.roles.clickable().length < 2) return false;
    return this.handOver.switchableRoles().length > 1 || this.input.text().trim() !== '' || this.mic.phase() === 'recording';
  });
  protected readonly handOverKey = computed(() => this.handOverNotice() ?? this.handOver.failureKey());
  protected readonly handOverDetailKey = computed(() => this.handOverNotice() ?? this.handOver.failureDetailKey());
  protected readonly handOverParams = this.handOver.failureParams;
  protected readonly canFold = computed(() => this.mic.phase() === 'idle');
  protected readonly foldRefusal = computed(() => (this.foldRefused() ? this.lostByFold() : null));
  protected readonly microphoneLocked = computed(() => this.turns.running() && this.mic.phase() !== 'recording');

  constructor() {
    const root = this.document.documentElement;
    root.classList.add(BAR_PAGE_CLASS);
    this.destroyRef.onDestroy(() => root.classList.remove(BAR_PAGE_CLASS));
    this.input.attach(this.field);
    effect(() => {
      const state = this.session.state();
      untracked(() => {
        if (state === 'SignedIn') this.enter();
        else if (state !== null) this.leave();
      });
    });
    effect(() => {
      this.settingsRevision();
      untracked(() => {
        if (!this.signedIn()) return;
        this.speech.refresh();
        this.mic.refresh();
      });
    });
    effect(() => {
      if (this.hidden()) untracked(() => this.speech.stop());
    });
    effect(() => {
      if (this.lostByFold() === null) untracked(() => this.foldRefused.set(false));
    });
    effect(() => {
      if (this.field() !== undefined) untracked(() => this.input.focus());
    });
    effect(() => {
      if (this.input.text().trim() === '' && this.mic.phase() === 'idle' && !this.handOver.pending()) {
        untracked(() => this.roles.forgetChoice());
      }
    });
    afterRenderEffect(() => {
      this.input.text();
      this.announcedRuns();
      this.roles.observe(this.field()?.runs() ?? [], this.turnOpen());
    });
  }

  ngOnInit(): void {
    this.publisher.start();
    this.settings.start();
    this.publisher.panelClosed.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.conversationShown.set(false));
    this.turns.answerEvents.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((event) => {
      if (event.kind !== 'begin') return;
      this.conversationShown.set(true);
      this.shell.sent(crypto.randomUUID());
    });
    this.turns.navigations.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.shell.openSettings());
    this.turns.guideOpenings.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.shell.openSettings());
    this.shell.ready();
    this.destroyRef.onDestroy(
      this.handOverTarget.register({
        check: (handOver) => this.refusalOf(handOver),
        commit: (handOver) => this.receive(handOver),
      }),
    );
    this.checkSession();
  }

  protected onVisibility(): void {
    this.hidden.set(this.document.visibilityState === 'hidden');
  }

  protected onFocus(): void {
    if (!this.signedIn()) {
      this.checkSession();
      return;
    }
    this.speech.refresh();
    this.mic.refresh();
    this.model.refresh();
    this.input.focus();
  }

  protected send(submission: KcBarSubmission): void {
    if (!this.canSend()) return;
    this.clearHandOverMessage();
    const target = this.roles.targetAtSend(submission.runs, this.turnOpen());
    if (target === null) this.input.send();
    else void this.handOverTo(target);
  }

  protected async onRoleIcon(): Promise<void> {
    if (!this.roleSwitchable()) return;
    this.clearHandOverMessage();
    const next = this.roles.nextRole();
    if (next === this.roles.own()) {
      this.roles.keepOwn();
    } else if (!this.roles.available().includes(next)) {
      this.handOver.switchTo(next);
    } else {
      this.roles.choose(next);
      await this.pass(next);
    }
    this.input.focus();
  }

  protected clearHandOverMessage(): void {
    this.handOverNotice.set(null);
    this.handOver.clearFailure();
  }

  protected stop(): void {
    this.turns.stop();
    this.input.focus();
  }

  protected stopSpeaking(): void {
    this.speech.stop();
    this.input.focus();
  }

  protected onTextChange(change: KcBarTextChange): void {
    this.input.change(change);
  }

  protected onDictated(dictation: KcBarDictation): void {
    this.input.dictated(dictation);
    afterNextRender(() => this.announcedRuns.update((count) => count + 1), { injector: this.injector });
  }

  protected onMicrophonePressed(): void {
    if (this.mic.talkModeOffered) this.input.focus();
  }

  protected fold(): void {
    if (!this.canFold()) return;
    if (this.lostByFold() !== null) {
      this.foldRefused.set(true);
      return;
    }
    this.speech.stop();
    this.mic.cancel();
    this.shell.close();
  }

  protected move(): void {
    this.shell.drag();
  }

  protected escape(): void {
    const shown = this.conversationShown();
    this.conversationShown.set(false);
    if (this.lostByFold() === null) this.shell.escape();
    else if (shown) this.shell.toggleConversation();
    else this.foldRefused.set(true);
  }

  protected toggleConversation(): void {
    this.conversationShown.update((shown) => !shown);
    this.shell.toggleConversation();
  }

  protected signIn(): void {
    if (this.shellWindow.hosted) this.shell.login();
    else void this.router.navigateByUrl(LOGIN_URL);
  }

  protected checkSession(): void {
    this.session.refresh().subscribe();
  }

  private enter(): void {
    this.turns.loadHistory();
    this.speech.refresh();
    this.mic.refresh();
    this.model.refresh();
  }

  private leave(): void {
    this.turns.reset();
    this.speech.stop();
    this.mic.cancel();
    this.input.clear();
    this.clearHandOverMessage();
    this.panel.requestClose();
    this.conversationShown.set(false);
  }

  private async handOverTo(role: KcBarRoleName): Promise<void> {
    const outcome = await this.handOver.send(this.frame(), role, MODE_SEND);
    if (outcome === KcHandOverResults.TAKEN) this.mic.resetCorrection();
    else this.input.focus();
  }

  private async pass(role: KcBarRoleName): Promise<void> {
    const outcome = await this.handOver.pressRole(this.frame(), role);
    if (outcome === KcHandOverResults.TAKEN) this.mic.resetCorrection();
    else if (outcome === KcHandOverResults.SWITCHED || outcome === KcHandOverResults.EMPTY || outcome === KcHandOverResults.UNSUPPORTED) {
      this.roles.resetToOwn();
    }
  }

  private refusalOf(handOver: KcHandOver): KcHandOverRefusal | null {
    const wouldSend = handOver.mode === MODE_SEND && handOver.provenOnThisPc && !holdsForeignText(handOver.runs);
    const refusal = receiveRefusal({
      signedIn: this.signedIn(),
      sessionKnown: this.session.state() !== null,
      occupied: this.occupied(),
      ready: !wouldSend || this.model.problem() === null,
      length: handOver.text.length,
      maxLength: this.maxChars,
    });
    if (refusal === 'not-ready' && this.signedIn()) this.model.refresh();
    return refusal;
  }

  private occupied(): boolean {
    return this.turnOpen() || this.turns.clearing() || this.mic.phase() !== 'idle' || this.input.text().trim() !== '';
  }

  private receive(handOver: KcHandOver): void {
    if (!this.signedIn()) return;
    const free = !this.occupied();
    const lines = singleLineRuns(handOver.runs);
    const runs = handOver.provenOnThisPc ? lines : foreignRuns(lines);
    this.clearHandOverMessage();
    this.frame().takeOver(runs);
    this.input.markTakenOver();
    this.roles.keepOwn();
    this.changes.detectChanges();
    if (handOver.mode === MODE_SEND) {
      if (free && handOver.provenOnThisPc && !holdsForeignText(runs) && this.canSend()) this.input.send();
      else this.handOverNotice.set(CHECK_FIRST_KEY);
    }
    this.input.focus();
  }
}

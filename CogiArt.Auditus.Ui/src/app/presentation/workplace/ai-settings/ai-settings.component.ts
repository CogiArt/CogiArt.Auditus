// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The section "KI" of the settings page: what the AI provider receives, a notice when the default model cannot write notes, and
 * the cards: first the AI of the common settings (own providers by default), then the AI providers (address, key, on/off), the models (update, add, switch on or off, delete, choose the
 * default), the log of the model update, the general settings (daily token budget) and the connected apps (the library's card:
 * other CogiArt apps that pull the AI providers; creating its code asks for a fresh sign-in). While a model of the common settings is
 * chosen (paused or not), providers, models and log are hidden, or folded under their own heading when connected apps get the own
 * providers. While the choice loads or cannot be loaded, all cards show. The page service loads the three lists
 * and the log when the section opens and is shared by the cards and their dialogs; it ends with the section.
 * @param loaded - Emits once, when the first load of the three lists has ended (answered or failed), so the page can scroll again after the cards have grown
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, OnInit, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AiSettingsPageService } from '../../../application/ai-settings/ai-settings-page.service';
import { GeneralSettingsCardComponent } from './general-settings-card/general-settings-card.component';
import { ModelsCardComponent } from './models-card/models-card.component';
import { ProvidersCardComponent } from './providers-card/providers-card.component';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { SyncLogCardComponent } from './sync-log-card/sync-log-card.component';
import { ConnectedAppsComponent } from './connected-apps/connected-apps.component';
import { SharedAiCardComponent } from './shared-ai-card/shared-ai-card.component';
import { SharedAiService } from '../../../application/ai-settings/shared-ai.service';

@Component({
  selector: 'app-ai-settings',
  imports: [TranslateModule, ExplanationComponent, ProvidersCardComponent, ModelsCardComponent, SyncLogCardComponent, GeneralSettingsCardComponent, ConnectedAppsComponent, SharedAiCardComponent],
  providers: [AiSettingsPageService],
  templateUrl: './ai-settings.component.html',
  styleUrl: './ai-settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiSettingsComponent implements OnInit {
  protected readonly page = inject(AiSettingsPageService);
  private readonly shared = inject(SharedAiService);
  protected readonly sharedChosen = computed(() => (this.shared.status()?.choice ?? null) !== null);
  /** Inside a page of several apps only Auditus' own values are shown; providers and models are that page's. */
  readonly generalOnly = input(false);
  readonly loaded = output<void>();
  /** Where providers, models and the log of the model update stand. */
  protected readonly ownCards = computed(() => {
    if (this.generalOnly()) return 'none';
    if (!this.sharedChosen()) return 'shown';
    return this.shared.status()?.connectedApps ? 'folded' : 'hidden';
  });

  constructor() {
    let seenLoading = false;
    let announced = false;
    effect(() => {
      const loading = this.page.loading();
      if (loading) {
        seenLoading = true;
      } else if (seenLoading && !announced) {
        announced = true;
        this.loaded.emit();
      }
    });
  }

  ngOnInit(): void {
    this.reload();
    if (this.generalOnly()) return;
    this.page.loadSyncLog();
    this.page.loadAdministration();
  }

  protected reload(): void {
    if (this.generalOnly()) this.page.loadSettings();
    else this.page.load();
  }
}

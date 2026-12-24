// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of installing or updating a channel plugin from a ZIP file, before anything is stored and after: start checks the size
 * (a package over the limit is refused here, the API checks again), reads the bytes once into memory and asks the API for the
 * preview (nothing is stored); confirm sends exactly these bytes with the SHA-256 of the preview and the SHA-256 of the installed
 * package the preview compared with, so the API installs what the owner saw over what the owner saw installed. When the installed
 * package changed in the meantime (409), the preview is asked again from the same bytes and says so; nothing is installed. A refusal becomes the i18n key of its fixed reason code (never a text of the plugin), or of the HTTP status; a 401 sets
 * sessionEnded and no text. An install needs a fresh sign-in: the fresh sign-in interceptor asks for it and sends the same bytes again;
 * when the owner cancels that, the service keeps the bytes and the preview, so the owner can confirm again without choosing the file anew.
 * One request at a time; an installed plugin is never sent again. After an install the shared plugin list is read again. Provided by
 * the preview dialog.
 * @param phase - Where the steps stand
 * @param preview - The answer of the preview; null before
 * @param installed - Id and version of the plugin as the API stored it; null before
 * @param refusalKey - i18n key of why the preview or the install was refused; null when there is none
 * @param sessionEnded - True after a 401
 * @param file - The ZIP file the owner chose
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { from, switchMap } from 'rxjs';
import { PLUGIN_PACKAGE_MAX_BYTES, PLUGIN_PACKAGE_MEDIA_TYPE } from '../../domain/constants/channel-plugins.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { ChannelPluginPreview } from '../../domain/models/channel-plugins/channel-plugin-preview.interface';
import { ChannelPluginInstalled } from '../../domain/models/channel-plugins/channel-plugin-installed.interface';
import { DataChannelPluginsService } from '../../infrastructure/api/data-channel-plugins.service';
import { LanguageService } from '@cogiart/common/language';
import { statusOf } from '../shared/http-status.helper';
import { ChannelPluginInstallPhase } from './channel-plugin-install-phase.type';
import { hasRefusalReason, refusalReasonKey } from './channel-plugin-refusal.helper';
import {
  PLUGIN_INSTALL_CONFIRM_KEY,
  PLUGIN_INSTALL_ERROR_KEYS,
  PLUGIN_INSTALLED_CHANGED_KEY,
  PLUGIN_REFUSAL_KEYS,
} from './channel-plugin-text-keys.constants';
import { ChannelPluginsStoreService } from './channel-plugins-store.service';

const TOO_LARGE_REASON = 'tooLarge';

@Injectable()
export class ChannelPluginInstallService {
  private readonly api = inject(DataChannelPluginsService);
  private readonly store = inject(ChannelPluginsStoreService);
  private readonly language = inject(LanguageService).language;
  private readonly destroyRef = inject(DestroyRef);
  private bytes: Blob | null = null;

  readonly phase = signal<ChannelPluginInstallPhase>('idle');
  readonly preview = signal<ChannelPluginPreview | null>(null);
  readonly installed = signal<ChannelPluginInstalled | null>(null);
  readonly refusalKey = signal<string | null>(null);
  readonly sessionEnded = signal(false);

  start(file: Blob): void {
    if (this.phase() !== 'idle') return;
    if (file.size > PLUGIN_PACKAGE_MAX_BYTES) {
      this.refuse(PLUGIN_REFUSAL_KEYS[TOO_LARGE_REASON]);
      return;
    }
    this.phase.set('previewing');
    from(file.arrayBuffer())
      .pipe(
        switchMap((buffer) => {
          const bytes = new Blob([buffer], { type: PLUGIN_PACKAGE_MEDIA_TYPE });
          this.bytes = bytes;
          return this.api.preview(bytes, this.language());
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (preview) => this.showPreview(preview, null),
        error: (error: unknown) => this.failed(error),
      });
  }

  confirm(): void {
    const preview = this.preview();
    const bytes = this.bytes;
    if (this.phase() !== 'preview' || preview === null || bytes === null) return;
    this.refusalKey.set(null);
    this.phase.set('installing');
    this.api
      .install(bytes, preview.sha256, preview.installedSha256)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (installed) => {
          this.bytes = null;
          this.installed.set(installed);
          this.phase.set('installed');
          this.store.load();
          this.store.changed();
        },
        error: (error: unknown) => this.installFailed(error, bytes),
      });
  }

  forget(): void {
    this.bytes = null;
  }

  private installFailed(error: unknown, bytes: Blob): void {
    const status = statusOf(error);
    if (status === HttpStatus.FORBIDDEN || status === HttpStatus.STEP_UP_CANCELLED) this.confirmAgain();
    else if (status === HttpStatus.CONFLICT) this.previewAgain(bytes);
    else this.failed(error);
  }

  private previewAgain(bytes: Blob): void {
    this.preview.set(null);
    this.phase.set('previewing');
    this.api
      .preview(bytes, this.language())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (preview) => this.showPreview(preview, PLUGIN_INSTALLED_CHANGED_KEY),
        error: (error: unknown) => this.failed(error),
      });
  }

  private showPreview(preview: ChannelPluginPreview, noticeKey: string | null): void {
    this.preview.set(preview);
    this.refusalKey.set(noticeKey);
    this.phase.set('preview');
  }

  private confirmAgain(): void {
    this.refusalKey.set(PLUGIN_INSTALL_CONFIRM_KEY);
    this.phase.set('preview');
  }

  private failed(error: unknown): void {
    this.bytes = null;
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) {
      this.sessionEnded.set(true);
      this.phase.set('refused');
      return;
    }
    if (this.phase() === 'installing') this.store.load();
    this.refuse(status === HttpStatus.BAD_REQUEST || hasRefusalReason(error) ? refusalReasonKey(error) : errorKeyFor(status, PLUGIN_INSTALL_ERROR_KEYS));
  }

  private refuse(key: string): void {
    this.refusalKey.set(key);
    this.phase.set('refused');
  }
}

// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that shows what a channel plugin package may do before anything is stored: name, version (for an update the installed one
 * too), author, homepage (a link only for a plain https address), and either that the package is signed or the clear warning that the
 * publisher is unknown and this code will read the messages of the channel. Then the hosts it contacts (fixed public hosts first, then
 * the server the owner enters, in words) with the visible warning that a plugin could pass on what it reads to these addresses and that
 * Auditus cannot tell this from a normal request, every route, and every POST route with its reason under the honest statement that
 * Auditus cannot prove that these only read. For an update it lists the access that is new (hosts, POST routes, routes that now send a
 * secret, routes that may now carry new query or body keys; the API names routes, the dialog shows their address and reason from the
 * package's own access, and a missing list counts as none). It lists the fields the account form will ask for, each with whether the plugin sees its value (a text or host field it
 * sees, a secret field never; a missing list counts as none). A package older than the installed version gets a clear warning and a confirm button that says it goes back to the older
 * version. Only then the confirm button installs exactly the previewed bytes. A refusal is shown by its fixed reason code in words (an
 * unknown code gets a general text). All text of the plugin is untrusted and only interpolated. While a request runs the dialog cannot
 * be closed; when the session ends it closes by itself. Open it with openGuardedDialog, a static backdrop, dismissWhenOwnerEnds false
 * and canLeave = allowDismiss(), and configure() it with the chosen file.
 * @param file - The ZIP file the owner chose; set by configure()
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, untracked } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { ChannelPluginInstallService } from '../../../../application/channel-plugins/channel-plugin-install.service';
import { PLUGIN_POST_METHOD } from '../../../../domain/constants/channel-plugins.constants';
import { safePluginHomepage } from '../../../../domain/helpers/plugin-homepage.helper';
import { isHostPlaceholder, orderedPluginHosts } from '../../../../domain/helpers/plugin-hosts.helper';
import { ChannelPluginFieldType } from '../../../../domain/models/channel-plugins/channel-plugin-field-type.type';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { PluginInstallResult } from './plugin-install-result.interface';
import { ShownRoute } from './shown-route.interface';

const SECRET_FIELD_TYPE: ChannelPluginFieldType = 'secret';
const CONFIRM_INSTALL_KEY = 'channel-plugins.preview.confirm';
const CONFIRM_UPDATE_KEY = 'channel-plugins.preview.confirm-update';
const CONFIRM_DOWNGRADE_KEY = 'channel-plugins.preview.confirm-downgrade';

@Component({
  selector: 'app-plugin-install-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, ExplanationComponent],
  providers: [ChannelPluginInstallService],
  templateUrl: './plugin-install-dialog.component.html',
  styleUrl: './plugin-install-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PluginInstallDialogComponent {
  readonly install = inject(ChannelPluginInstallService);
  private readonly activeModal = inject(NgbActiveModal);
  private left = false;

  readonly preview = this.install.preview;
  readonly busy = computed(() => this.install.phase() === 'previewing' || this.install.phase() === 'installing');
  readonly homepage = computed(() => safePluginHomepage(this.preview()?.homepage));
  readonly hosts = computed(() => orderedPluginHosts(this.preview()?.access.hosts ?? []));
  readonly routes = computed(() => this.preview()?.access.routes ?? []);
  readonly postRoutes = computed(() => this.routes().filter((route) => route.method === PLUGIN_POST_METHOD));
  readonly newAccess = computed(() => this.preview()?.newAccess ?? null);
  readonly fields = computed(() => this.preview()?.fields ?? []);
  readonly secretType = SECRET_FIELD_TYPE;
  readonly isUpdate = computed(() => (this.preview()?.installedVersion ?? null) !== null);
  readonly confirmKey = computed(() => {
    if (this.preview()?.isDowngrade) return CONFIRM_DOWNGRADE_KEY;
    return this.isUpdate() ? CONFIRM_UPDATE_KEY : CONFIRM_INSTALL_KEY;
  });
  readonly addedPostRoutes = computed(() => (this.newAccess()?.postRoutes ?? []).map((name) => this.routeNamed(name)));
  readonly widenedRoutes = computed(() => (this.newAccess()?.widenedRoutes ?? []).map((name) => this.routeNamed(name)));
  readonly nothingNew = computed(() => {
    const added = this.newAccess();
    return (
      added === null ||
      (added.hosts.length === 0 && added.postRoutes.length === 0 && added.secretRoutes.length === 0 && this.widenedRoutes().length === 0)
    );
  });

  constructor() {
    effect(() => {
      const installed = this.install.installed();
      const ended = this.install.sessionEnded();
      if (installed !== null || ended) untracked(() => this.leave());
    });
  }

  configure(file: Blob): void {
    this.install.start(file);
  }

  isEnteredHost(host: string): boolean {
    return isHostPlaceholder(host);
  }

  confirm(): void {
    this.install.confirm();
  }

  allowDismiss(): boolean {
    if (this.busy()) return false;
    this.install.forget();
    return true;
  }

  cancel(): void {
    if (this.allowDismiss()) this.leave();
  }

  private leave(): void {
    if (this.left) return;
    this.left = true;
    const installed = this.install.installed();
    this.install.forget();
    if (installed === null) {
      this.activeModal.dismiss();
      return;
    }
    const result: PluginInstallResult = { name: this.preview()?.name ?? installed.id, updated: this.isUpdate() };
    this.activeModal.close(result);
  }

  private routeNamed(name: string): ShownRoute {
    const route = this.routes().find((candidate) => candidate.name === name);
    return { name, address: route === undefined ? name : route.host + route.path, reason: route?.reason ?? '' };
  }
}

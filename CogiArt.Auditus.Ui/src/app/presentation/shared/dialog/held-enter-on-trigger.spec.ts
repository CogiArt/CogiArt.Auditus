// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, inject, Injector } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { pressEnter } from '@cogiart/common/core/refuse-held-key/press-keys.testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SessionService } from '../../../application/session/session.service';
import { ConfirmDialogComponent } from '../confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from './open-guarded-dialog.helper';
import { inModal, modalIsOpen, nextFrame, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';

@Component({
  selector: 'app-held-key-opener',
  template: '<button type="button" id="open" (click)="open()">open</button>',
})
class OpenerComponent {
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  opened = 0;

  open(): void {
    this.opened++;
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, { injector: this.injector, titleId: 'confirm-dialog-title' });
    dialog.result.catch(() => undefined);
  }
}

describe('the trigger of a dialog', () => {
  let opener: ComponentFixture<OpenerComponent>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [OpenerComponent],
      providers: [noAnimationProvider, englishTranslation(), { provide: SessionService, useValue: { state: () => 'SignedIn' } }],
    });
    useEnglish();
    opener = TestBed.createComponent(OpenerComponent);
    document.body.appendChild(opener.nativeElement);
    await renderAll(opener);
  });

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    (opener.nativeElement as HTMLElement).remove();
  });

  const trigger = (): HTMLButtonElement => (opener.nativeElement as HTMLElement).querySelector('#open') as HTMLButtonElement;

  it('does not open the dialog again with the Enter that just confirmed it, and opens it with a fresh one', async () => {
    trigger().focus();
    pressEnter(trigger());
    await renderAll(opener);

    pressEnter(inModal<HTMLButtonElement>('.btn-danger'));
    await renderAll(opener);
    await nextFrame();
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger()));

    pressEnter(trigger(), true);
    await renderAll(opener);
    expect(modalIsOpen()).toBe(false);
    expect(opener.componentInstance.opened).toBe(1);

    pressEnter(trigger());
    await renderAll(opener);
    expect(opener.componentInstance.opened).toBe(2);
  });
});

// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ConfirmDialogComponent } from './confirm-dialog.component';
import { pressEnter } from '@cogiart/common/core/refuse-held-key/press-keys.testing';

describe('ConfirmDialogComponent', () => {
  const create = () => {
    const activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ConfirmDialogComponent],
      providers: [
        { provide: NgbActiveModal, useValue: activeModal },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(ConfirmDialogComponent);
    fixture.componentInstance.configure({ titleKey: 'common.delete', message: 'Delete this mailbox?', confirmKey: 'common.delete' });
    fixture.detectChanges();
    return { activeModal, fixture, host: fixture.nativeElement as HTMLElement };
  };

  it('shows the translated title and the given message after configure()', () => {
    const { host } = create();

    expect(host.querySelector('.modal-title')?.textContent).toBe('Delete');
    expect(host.querySelector('.modal-body p')?.textContent).toBe('Delete this mailbox?');
  });

  it('keeps the message in one paragraph unless one line per value is asked for', () => {
    const { fixture, host } = create();
    const message = host.querySelector('.modal-body p') as HTMLElement;
    expect(message.classList).not.toContain('multiline');

    fixture.componentInstance.configure({ titleKey: 'common.delete', message: 'a', confirmKey: 'common.delete', multiline: true });
    fixture.detectChanges();

    expect(message.classList).toContain('multiline');
  });

  it('closes with true on confirm', () => {
    const { activeModal, host } = create();

    (host.querySelector('.btn-danger') as HTMLButtonElement).click();

    expect(activeModal.close).toHaveBeenCalledWith(true);
    expect(activeModal.dismiss).not.toHaveBeenCalled();
  });

  it('dismisses on cancel', () => {
    const { activeModal, host } = create();

    (host.querySelector('.btn-secondary') as HTMLButtonElement).click();

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('does not confirm with an Enter that was held when the focus arrived, and confirms with a fresh one', () => {
    const { activeModal, host } = create();
    const confirm = host.querySelector('.btn-danger') as HTMLButtonElement;

    pressEnter(confirm, true);
    expect(activeModal.close).not.toHaveBeenCalled();

    pressEnter(confirm);
    expect(activeModal.close).toHaveBeenCalledWith(true);
  });
});

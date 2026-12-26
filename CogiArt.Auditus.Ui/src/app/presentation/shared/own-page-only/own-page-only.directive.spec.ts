// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { OwnPageOnlyDirective } from './own-page-only.directive';

@Component({
  imports: [OwnPageOnlyDirective],
  template: `<div appOwnPageOnly="/settings#accounts" (returned)="reads = reads + 1">
    <button type="button" id="write" (click)="writes = writes + 1">Add</button>
    <input type="checkbox" id="switch" />
    <button type="button" id="free" data-page-free (click)="shows = shows + 1">More</button>
  </div>`,
})
class HostComponent {
  writes = 0;
  shows = 0;
  reads = 0;
}

describe('OwnPageOnlyDirective', () => {
  const open = vi.fn();

  const render = (framed: boolean) => {
    const outside = { ownAddress: 'https://auditus.example.org', toast: vi.fn() };
    TestBed.configureTestingModule({ providers: framed ? [{ provide: KC_FRAME_OUTSIDE, useValue: outside }] : [] });
    const fixture = TestBed.createComponent(HostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const element = (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`#${id}`) as HTMLInputElement;
    return { host: fixture.componentInstance, element };
  };

  beforeEach(() => {
    open.mockReset();
    vi.spyOn(window, 'open').mockImplementation(open);
  });

  afterEach(() => vi.restoreAllMocks());

  it('changes nothing for Auditus alone', () => {
    const { host, element } = render(false);

    element('write').click();

    expect(host.writes).toBe(1);
    expect(open).not.toHaveBeenCalled();
  });

  it('inside a page of several apps opens its own page at the area instead of writing, and reads again after the return', () => {
    const { host, element } = render(true);

    element('write').click();
    element('switch').click();

    expect(host.writes).toBe(0);
    expect(element('switch').checked).toBe(false);
    expect(open).toHaveBeenCalledWith('https://auditus.example.org/settings#accounts', '_blank', 'noopener,noreferrer');
    window.dispatchEvent(new Event('focus'));
    window.dispatchEvent(new Event('focus'));
    expect(host.reads).toBe(1);
  });

  it('leaves usable what only shows something', () => {
    const { host, element } = render(true);

    element('free').click();

    expect(host.shows).toBe(1);
    expect(open).not.toHaveBeenCalled();
  });
});

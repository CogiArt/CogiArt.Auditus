// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { ShellWindowService } from '../shell/shell-window.service';
import { AssistantTurnMirrorService } from './assistant-turn-mirror.service';
import { assistantTurnServiceFactory } from './assistant-turn-service.factory';
import { AssistantTurnService } from './assistant-turn.service';

describe('assistantTurnServiceFactory', () => {
  const create = (usesMirror: boolean): AssistantTurnService => {
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideHttpClient(),
        { provide: BROADCAST_PORT_FACTORY, useValue: new FakeBroadcast().open },
        { provide: ShellWindowService, useValue: { hosted: usesMirror, usesMirror } },
        { provide: AssistantTurnService, useFactory: assistantTurnServiceFactory },
      ],
    });
    return TestBed.inject(AssistantTurnService);
  };

  it('gives a window that mirrors the bar the mirror', () => {
    expect(create(true)).toBeInstanceOf(AssistantTurnMirrorService);
  });

  it('gives the bar and a plain browser their own turns', () => {
    const service = create(false);

    expect(service).toBeInstanceOf(AssistantTurnService);
    expect(service).not.toBeInstanceOf(AssistantTurnMirrorService);
  });
});

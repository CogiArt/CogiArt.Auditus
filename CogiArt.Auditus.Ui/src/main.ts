// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <reference types="@angular/localize" />

/**
 * Starts the Auditus web UI with zone-based change detection (as Klacks.Ui does).
 * It leaves card and head of its chat panel to a page of several apps that draws them.
 */
import { provideZoneChangeDetection } from '@angular/core';
import { kcStartApp } from '@cogiart/common/frame/outside';
import { AppComponent } from './app/app.component';
import { appConfig } from './app/app.config';

kcStartApp(AppComponent, { ...appConfig, providers: [provideZoneChangeDetection(), ...appConfig.providers] }, { panelOutside: true })
  .catch((error: unknown) => console.error(error));

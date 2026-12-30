// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { inject } from '@angular/core';
import { auditusUnsavedInputGuard } from './application/shell/unsaved-input.guard';
import { Router, Routes } from '@angular/router';
import { KcHouseReturnComponent } from '@cogiart/common/house-return';
import { sessionStateResolver } from './application/session/session-state.resolver';
import { setupRequiredGuard } from './application/session/setup-required.guard';
import { signedInGuard } from './application/session/signed-in.guard';
import { signedOutGuard } from './application/session/signed-out.guard';
import { AppPaths, SETTINGS_ACCOUNTS_FRAGMENT } from './domain/constants/app-paths.constants';
import { noteLinkMatcher } from './presentation/workplace/notes/note-link/note-link.matcher';
import { HEADER_SEARCH_ROUTE_DATA, MESSAGES_HEADER_SEARCH, NOTES_HEADER_SEARCH } from './presentation/surface/header/header-search.constants';
import { ShellComponent } from './presentation/surface/shell/shell.component';

export const routes: Routes = [
  // First, static and without a guard: the page reads its one-time value from the address before anything may move it.
  { path: AppPaths.FROM_HOUSE, component: KcHouseReturnComponent },
  {
    path: AppPaths.SETUP,
    canActivate: [setupRequiredGuard],
    loadComponent: () => import('./presentation/auth/setup/setup.component').then((m) => m.SetupComponent),
  },
  {
    path: AppPaths.LOGIN,
    canActivate: [signedOutGuard],
    loadComponent: () => import('./presentation/auth/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: AppPaths.BAR,
    loadComponent: () => import('./presentation/bar/bar.component').then((m) => m.BarComponent),
  },
  {
    path: AppPaths.PANEL,
    loadComponent: () => import('./presentation/panel/panel.component').then((m) => m.PanelComponent),
  },
  {
    path: AppPaths.CANCEL_CHANGES,
    resolve: { session: sessionStateResolver },
    loadComponent: () => import('./presentation/auth/cancel-changes/cancel-changes.component').then((m) => m.CancelChangesComponent),
  },
  {
    path: AppPaths.LICENCE,
    loadComponent: () => import('./presentation/legal/licence/licence.component').then((m) => m.LicenceComponent),
  },
  {
    path: AppPaths.THIRD_PARTY_LICENCES,
    loadComponent: () =>
      import('./presentation/legal/third-party-licences/third-party-licences.component').then((m) => m.ThirdPartyLicencesComponent),
  },
  {
    path: AppPaths.IMPRINT,
    loadComponent: () => import('./presentation/legal/imprint/imprint.component').then((m) => m.ImprintComponent),
  },
  {
    path: AppPaths.PRIVACY,
    loadComponent: () => import('./presentation/legal/privacy/privacy.component').then((m) => m.PrivacyComponent),
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [signedInGuard],
    runGuardsAndResolvers: 'always',
    children: [
      { path: '', pathMatch: 'full', redirectTo: AppPaths.DASHBOARD },
      {
        path: AppPaths.DASHBOARD,
        loadComponent: () => import('./presentation/workplace/dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: AppPaths.NOTES,
        data: { [HEADER_SEARCH_ROUTE_DATA]: NOTES_HEADER_SEARCH },
        loadComponent: () => import('./presentation/workplace/notes/notes.component').then((m) => m.NotesComponent),
      },
      {
        matcher: noteLinkMatcher,
        loadComponent: () => import('./presentation/workplace/notes/note-link/note-link.component').then((m) => m.NoteLinkComponent),
      },
      {
        path: AppPaths.MAILBOXES,
        redirectTo: () => inject(Router).createUrlTree([`/${AppPaths.SETTINGS}`], { fragment: SETTINGS_ACCOUNTS_FRAGMENT }),
      },
      {
        path: AppPaths.MESSAGES,
        data: { [HEADER_SEARCH_ROUTE_DATA]: MESSAGES_HEADER_SEARCH },
        loadComponent: () => import('./presentation/workplace/messages/messages.component').then((m) => m.MessagesComponent),
      },
      { path: AppPaths.AI_SETTINGS, redirectTo: () => inject(Router).createUrlTree([`/${AppPaths.SETTINGS}`]) },
      {
        path: AppPaths.SETTINGS,
        canDeactivate: [auditusUnsavedInputGuard],
        loadComponent: () => import('./presentation/workplace/settings/settings.component').then((m) => m.SettingsComponent),
      },
      {
        path: AppPaths.RUN,
        loadComponent: () => import('./presentation/workplace/run/run.component').then((m) => m.RunComponent),
      },
      {
        path: AppPaths.PROFILE,
        canDeactivate: [auditusUnsavedInputGuard],
        loadComponent: () => import('./presentation/workplace/profile/profile-home/profile-home.component').then((m) => m.ProfileHomeComponent),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];

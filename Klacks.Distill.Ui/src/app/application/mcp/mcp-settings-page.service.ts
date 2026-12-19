// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of Distill's main switch in the card "External AI tools (MCP)" of the settings page. A failed load becomes an i18n key, a
 * 401 gives none (the sign-in page takes over); the last good value stays. setEnabled returns the i18n key of a refusal or that the
 * session ended; a stored switch reloads. The tokens are the token card's of Klacks.Common. Provided by the card, so the data ends
 * with it.
 * @param settings - The switch; null before the first answer
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { mcpErrorKey } from '../../domain/helpers/mcp-error-key.helper';
import { McpSettings } from '../../domain/models/mcp/mcp-settings.interface';
import { DataMcpService } from '../../infrastructure/api/data-mcp.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';

const WRITTEN: WriteResult = { errorKey: null, sessionEnded: false };

@Injectable()
export class McpSettingsPageService {
  private readonly api = inject(DataMcpService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly settingsResource = new LoadedResource<McpSettings | null>(() => this.api.settings(), null, this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;

  load(): void {
    this.settingsResource.load();
  }

  setEnabled(enabled: boolean): Observable<WriteResult> {
    return this.api.updateSettings(enabled).pipe(
      tap(() => this.settingsResource.load()),
      map((): WriteResult => WRITTEN),
      catchError((error: unknown) => of(this.refused(error))),
    );
  }

  private refused(error: unknown): WriteResult {
    const status = statusOf(error);
    return {
      errorKey: mcpErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
      sessionEnded: status === HttpStatus.UNAUTHORIZED,
    };
  }
}

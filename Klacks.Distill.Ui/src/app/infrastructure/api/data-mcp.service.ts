// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of Distill's main switch of the access for external AI tools (MCP): read and set it. The tokens are the routes of the
 * token card of Klacks.Common. The guard header comes from the interceptor. Nothing is repeated: a refused write fails the same way
 * again.
 * @param enabled - The new state of the main switch
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { McpSettings } from '../../domain/models/mcp/mcp-settings.interface';

@Injectable({ providedIn: 'root' })
export class DataMcpService {
  private readonly http = inject(HttpClient);

  settings(): Observable<McpSettings> {
    return this.http.get<McpSettings>(ApiRoutes.MCP_ACCESS);
  }

  updateSettings(enabled: boolean): Observable<void> {
    return this.http.put<void>(ApiRoutes.MCP_ACCESS, { enabled });
  }
}

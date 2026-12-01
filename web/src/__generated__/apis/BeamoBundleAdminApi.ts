/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { GET } from '@/constants';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { POST } from '@/constants';
import type { BundleUpdateRun } from '@/__generated__/schemas/BundleUpdateRun';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';
import type { UpdateRunRequest } from '@/__generated__/schemas/UpdateRunRequest';
import type { UpdateRunState } from '@/__generated__/schemas/enums/UpdateRunState';
import type { UpdateRunSummary } from '@/__generated__/schemas/UpdateRunSummary';
import type { UpdateRunSummaryCursorPagedResult } from '@/__generated__/schemas/UpdateRunSummaryCursorPagedResult';
import type { UpdateTargetCursorPagedResult } from '@/__generated__/schemas/UpdateTargetCursorPagedResult';
import type { UpdateTargetState } from '@/__generated__/schemas/enums/UpdateTargetState';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param state - The `state` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetAdminUpdateRuns(requester: HttpRequester, cursor?: string, limit?: number, state?: UpdateRunState, gamertag?: string): Promise<HttpResponse<UpdateRunSummaryCursorPagedResult>> {
  let endpoint = "/api/beamo/admin/update-runs";
  
  // Make the API request
  return makeApiRequest<UpdateRunSummaryCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
      limit,
      state
    },
    g: gamertag,
    w: true
  });
}

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param id - The `id` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetAdminUpdateRunsRun(requester: HttpRequester, id?: string, gamertag?: string): Promise<HttpResponse<BundleUpdateRun>> {
  let endpoint = "/api/beamo/admin/update-runs/run";
  
  // Make the API request
  return makeApiRequest<BundleUpdateRun>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      id
    },
    g: gamertag,
    w: true
  });
}

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param id - The `id` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param state - The `state` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetAdminUpdateRunsTargets(requester: HttpRequester, cursor?: string, id?: string, limit?: number, state?: UpdateTargetState, gamertag?: string): Promise<HttpResponse<UpdateTargetCursorPagedResult>> {
  let endpoint = "/api/beamo/admin/update-runs/targets";
  
  // Make the API request
  return makeApiRequest<UpdateTargetCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
      id,
      limit,
      state
    },
    g: gamertag,
    w: true
  });
}

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `UpdateRunRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostAdminUpdateRunsPause(requester: HttpRequester, payload: UpdateRunRequest, gamertag?: string): Promise<HttpResponse<UpdateRunSummary>> {
  let endpoint = "/api/beamo/admin/update-runs/pause";
  
  // Make the API request
  return makeApiRequest<UpdateRunSummary, UpdateRunRequest>({
    r: requester,
    e: endpoint,
    m: POST,
    p: payload,
    g: gamertag,
    w: true
  });
}

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `UpdateRunRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostAdminUpdateRunsResume(requester: HttpRequester, payload: UpdateRunRequest, gamertag?: string): Promise<HttpResponse<UpdateRunSummary>> {
  let endpoint = "/api/beamo/admin/update-runs/resume";
  
  // Make the API request
  return makeApiRequest<UpdateRunSummary, UpdateRunRequest>({
    r: requester,
    e: endpoint,
    m: POST,
    p: payload,
    g: gamertag,
    w: true
  });
}

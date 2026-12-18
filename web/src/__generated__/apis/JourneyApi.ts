/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { DELETE } from '@/constants';
import { endpointEncoder } from '@/utils/endpointEncoder';
import { GET } from '@/constants';
import { journeyIdPlaceholder } from '@/__generated__/apis/constants';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { POST } from '@/constants';
import { versionPlaceholder } from '@/__generated__/apis/constants';
import type { ApiJourneysArchivePostJourneyResponse } from '@/__generated__/schemas/ApiJourneysArchivePostJourneyResponse';
import type { ApiJourneysCancelPostJourneyResponse } from '@/__generated__/schemas/ApiJourneysCancelPostJourneyResponse';
import type { ApiJourneysDeleteJourneyResponse } from '@/__generated__/schemas/ApiJourneysDeleteJourneyResponse';
import type { ApiJourneysRejectPostJourneyResponse } from '@/__generated__/schemas/ApiJourneysRejectPostJourneyResponse';
import type { ApiJourneysUnarchivePostJourneyResponse } from '@/__generated__/schemas/ApiJourneysUnarchivePostJourneyResponse';
import type { ApiJourneysWindDownPostJourneyResponse } from '@/__generated__/schemas/ApiJourneysWindDownPostJourneyResponse';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';
import type { JourneyFunnelDto } from '@/__generated__/schemas/JourneyFunnelDto';
import type { JourneyGraphDto } from '@/__generated__/schemas/JourneyGraphDto';
import type { JourneyLifecycle } from '@/__generated__/schemas/enums/JourneyLifecycle';
import type { JourneyStatusDto } from '@/__generated__/schemas/JourneyStatusDto';
import type { JourneySummaryDtoJourneyPageDto } from '@/__generated__/schemas/JourneySummaryDtoJourneyPageDto';
import type { NewVersionResponseDto } from '@/__generated__/schemas/NewVersionResponseDto';
import type { QueueCheckDto } from '@/__generated__/schemas/QueueCheckDto';
import type { RejectRequestDto } from '@/__generated__/schemas/RejectRequestDto';
import type { ReviewResponseDto } from '@/__generated__/schemas/ReviewResponseDto';
import type { SaveDraftResponseDto } from '@/__generated__/schemas/SaveDraftResponseDto';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `JourneyGraphDto` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostDraft(requester: HttpRequester, payload: JourneyGraphDto, gamertag?: string): Promise<HttpResponse<SaveDraftResponseDto>> {
  let endpoint = "/api/journeys/draft";
  
  // Make the API request
  return makeApiRequest<SaveDraftResponseDto, JourneyGraphDto>({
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
 * @param payload - The `JourneyGraphDto` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostSubmit(requester: HttpRequester, payload: JourneyGraphDto, gamertag?: string): Promise<HttpResponse<ReviewResponseDto>> {
  let endpoint = "/api/journeys/submit";
  
  // Make the API request
  return makeApiRequest<ReviewResponseDto, JourneyGraphDto>({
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param override - The `override` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostSchedule(requester: HttpRequester, journeyId: string, version: number, override?: boolean, gamertag?: string): Promise<HttpResponse<ReviewResponseDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/schedule".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ReviewResponseDto>({
    r: requester,
    e: endpoint,
    m: POST,
    q: {
      override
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
 * @param payload - The `JourneyGraphDto` instance to use for the API request
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param override - The `override` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostScheduleWithEdits(requester: HttpRequester, journeyId: string, version: number, payload: JourneyGraphDto, override?: boolean, gamertag?: string): Promise<HttpResponse<ReviewResponseDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/schedule-with-edits".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ReviewResponseDto, JourneyGraphDto>({
    r: requester,
    e: endpoint,
    m: POST,
    q: {
      override
    },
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysGetQueueCheck(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<QueueCheckDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/queue-check".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<QueueCheckDto>({
    r: requester,
    e: endpoint,
    m: GET,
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
 * @param payload - The `RejectRequestDto` instance to use for the API request
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostReject(requester: HttpRequester, journeyId: string, version: number, payload: RejectRequestDto, gamertag?: string): Promise<HttpResponse<ApiJourneysRejectPostJourneyResponse>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/reject".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ApiJourneysRejectPostJourneyResponse, RejectRequestDto>({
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostCancel(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<ApiJourneysCancelPostJourneyResponse>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/cancel".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ApiJourneysCancelPostJourneyResponse>({
    r: requester,
    e: endpoint,
    m: POST,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostRestore(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<ReviewResponseDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/restore".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ReviewResponseDto>({
    r: requester,
    e: endpoint,
    m: POST,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostNewVersion(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<NewVersionResponseDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/new-version".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<NewVersionResponseDto>({
    r: requester,
    e: endpoint,
    m: POST,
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
 * @param createdAfter - The `createdAfter` parameter to include in the API request.
 * @param createdBefore - The `createdBefore` parameter to include in the API request.
 * @param createdBy - The `createdBy` parameter to include in the API request.
 * @param descending - The `descending` parameter to include in the API request.
 * @param includeArchived - The `includeArchived` parameter to include in the API request.
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param name - The `name` parameter to include in the API request.
 * @param phase - The `phase` parameter to include in the API request.
 * @param publishedAfter - The `publishedAfter` parameter to include in the API request.
 * @param publishedBefore - The `publishedBefore` parameter to include in the API request.
 * @param publishedBy - The `publishedBy` parameter to include in the API request.
 * @param realm - The `realm` parameter to include in the API request.
 * @param segment - The `segment` parameter to include in the API request.
 * @param skip - The `skip` parameter to include in the API request.
 * @param sort - The `sort` parameter to include in the API request.
 * @param tag - The `tag` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysGet(requester: HttpRequester, createdAfter?: Date, createdBefore?: Date, createdBy?: string, descending?: boolean, includeArchived?: boolean, journeyId?: string, limit?: number, name?: string, phase?: JourneyLifecycle[], publishedAfter?: Date, publishedBefore?: Date, publishedBy?: string, realm?: string, segment?: string, skip?: number, sort?: unknown, tag?: string, gamertag?: string): Promise<HttpResponse<JourneySummaryDtoJourneyPageDto>> {
  let endpoint = "/api/journeys";
  
  // Make the API request
  return makeApiRequest<JourneySummaryDtoJourneyPageDto>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      createdAfter,
      createdBefore,
      createdBy,
      descending,
      includeArchived,
      journeyId,
      limit,
      name,
      phase,
      publishedAfter,
      publishedBefore,
      publishedBy,
      realm,
      segment,
      skip,
      sort,
      tag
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysGetByJourneyIdAndVersion(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<JourneyGraphDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<JourneyGraphDto>({
    r: requester,
    e: endpoint,
    m: GET,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysDelete(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<ApiJourneysDeleteJourneyResponse>> {
  let endpoint = "/api/journeys/{journeyId}/{version}".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ApiJourneysDeleteJourneyResponse>({
    r: requester,
    e: endpoint,
    m: DELETE,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysGetStatus(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<JourneyStatusDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/status".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<JourneyStatusDto>({
    r: requester,
    e: endpoint,
    m: GET,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param live - The `live` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysGetFunnel(requester: HttpRequester, journeyId: string, version: number, live?: boolean, gamertag?: string): Promise<HttpResponse<JourneyFunnelDto>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/funnel".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<JourneyFunnelDto>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      live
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostWindDown(requester: HttpRequester, journeyId: string, version: number, gamertag?: string): Promise<HttpResponse<ApiJourneysWindDownPostJourneyResponse>> {
  let endpoint = "/api/journeys/{journeyId}/{version}/wind-down".replace(journeyIdPlaceholder, endpointEncoder(journeyId)).replace(versionPlaceholder, endpointEncoder(version));
  
  // Make the API request
  return makeApiRequest<ApiJourneysWindDownPostJourneyResponse>({
    r: requester,
    e: endpoint,
    m: POST,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostArchiveByJourneyId(requester: HttpRequester, journeyId: string, gamertag?: string): Promise<HttpResponse<ApiJourneysArchivePostJourneyResponse>> {
  let endpoint = "/api/journeys/{journeyId}/archive".replace(journeyIdPlaceholder, endpointEncoder(journeyId));
  
  // Make the API request
  return makeApiRequest<ApiJourneysArchivePostJourneyResponse>({
    r: requester,
    e: endpoint,
    m: POST,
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
 * @param journeyId - The `journeyId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function journeysPostUnarchiveByJourneyId(requester: HttpRequester, journeyId: string, gamertag?: string): Promise<HttpResponse<ApiJourneysUnarchivePostJourneyResponse>> {
  let endpoint = "/api/journeys/{journeyId}/unarchive".replace(journeyIdPlaceholder, endpointEncoder(journeyId));
  
  // Make the API request
  return makeApiRequest<ApiJourneysUnarchivePostJourneyResponse>({
    r: requester,
    e: endpoint,
    m: POST,
    g: gamertag,
    w: true
  });
}

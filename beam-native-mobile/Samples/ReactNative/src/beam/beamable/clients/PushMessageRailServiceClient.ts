/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { BeamMicroServiceClient, type BeamBase } from '@beamable/sdk';
import type * as Types from './types';

declare module '@beamable/sdk' {
  interface BeamBase {
    /**
     * Access the PushMessageRailService microservice.
     * @remarks Before accessing this property, register it first via the `use` method.
     * @example
     * ```ts
     * // client-side:
     * beam.use(PushMessageRailServiceClient);
     * beam.pushMessageRailServiceClient.serviceName;
     * // server-side:
     * beamServer.use(PushMessageRailServiceClient);
     * beamServer.pushMessageRailServiceClient.serviceName;
     * ```
     */
    pushMessageRailServiceClient: PushMessageRailServiceClient;
  }
}

export class PushMessageRailServiceClient extends BeamMicroServiceClient {
  readonly federationIds = {
    push: "push"
  } as const;
  
  constructor(
    beam: BeamBase
  ) {
    super(beam);
  }
  
  get serviceName(): string {
    return "PushMessageRailService";
  }
  
  async getNotificationStyleConfig(): Promise<Types.NotificationStyleConfigDto> {
    return this.request({
      endpoint: "GetNotificationStyleConfig",
      withAuth: true
    });
  }
  
  async saveNotificationStyleConfig(params: Types.SaveNotificationStyleConfigRequestArgs): Promise<Types.NotificationStyleConfigDto> {
    return this.request({
      endpoint: "SaveNotificationStyleConfig",
      payload: params,
      withAuth: true
    });
  }
  
  async listMyDevices(): Promise<Types.DeviceList> {
    return this.request({
      endpoint: "ListMyDevices",
      withAuth: true
    });
  }
  
  async checkPushConfig(): Promise<Types.PushConfigStatus> {
    return this.request({
      endpoint: "CheckPushConfig",
      withAuth: true
    });
  }
  
  async listOptedInPlayers(): Promise<Types.OptedInPlayerList> {
    return this.request({
      endpoint: "ListOptedInPlayers",
      withAuth: true
    });
  }
  
  async listLiveActivities(params: Types.ListLiveActivitiesRequestArgs): Promise<Types.LiveActivityList> {
    return this.request({
      endpoint: "ListLiveActivities",
      payload: params,
      withAuth: true
    });
  }
}

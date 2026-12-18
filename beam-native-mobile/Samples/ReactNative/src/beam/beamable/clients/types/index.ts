/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

export type StatEntry = { 
  key: string; 
  value: string; 
};

export type StatListResponse = { 
  items: StatEntry[]; 
  playerId: bigint | string; 
};

export type StatResult = { 
  success: boolean; 
  key: string; 
  value: string; 
  message: string; 
};

export type SetMyStatRequestArgs = { 
  key: string; 
  value: string; 
};

export type AddToMyStatRequestArgs = { 
  key: string; 
  amount: bigint | string; 
};

export type DeleteMyStatRequestArgs = { 
  key: string; 
};

export type CreatedPlayer = { 
  playerId: bigint | string; 
  value: string; 
};

export type BulkCreateResult = { 
  success: boolean; 
  requested: number; 
  created: number; 
  players: CreatedPlayer[]; 
  message: string; 
};

export type CreatePlayersWithStatRequestArgs = { 
  count: number; 
  key: string; 
  value: string; 
};

export type GetPlayerStatsRequestArgs = { 
  playerId: bigint | string; 
};

export type SetPlayerStatRequestArgs = { 
  playerId: bigint | string; 
  key: string; 
  value: string; 
};

export type NotificationFieldDto = { 
  id: string; 
  label: string; 
  type: string; 
  options: string[]; 
  required: boolean; 
  defaultValue: string; 
  help: string; 
  section: string; 
};

export type NotificationStyleDto = { 
  id: string; 
  label: string; 
  fieldIds: string[]; 
  delivery: string; 
  attributesType: string; 
  attributeFieldIds: string[]; 
  contentStateFieldIds: string[]; 
  contentStateDefaultsJson: string; 
};

export type NotificationStyleConfigDto = { 
  fields: NotificationFieldDto[]; 
  styles: NotificationStyleDto[]; 
};

export type SaveNotificationStyleConfigRequestArgs = { 
  config: NotificationStyleConfigDto; 
};

export type DeviceInfo = { 
  token: string; 
  platform: string; 
  environment: string; 
  updatedAt: bigint | string; 
};

export type DeviceList = { 
  devices: DeviceInfo[]; 
};

export type PushConfigStatus = { 
  apnsConfigured: boolean; 
  apnsSummary: string; 
  apnsKeyLoaded: boolean; 
  apnsProbe: string; 
  fcmConfigured: boolean; 
  fcmPrivateKeyLoaded: boolean; 
  fcmSummary: string; 
  apnsMissingKeys: string[]; 
  fcmMissingKeys: string[]; 
  apnsInvalidReason: string; 
  fcmInvalidReason: string; 
  secretsReadable: boolean; 
  secretsError: string; 
  message: string; 
};

export type OptedInPlayer = { 
  playerId: bigint | string; 
  deviceCount: number; 
  platforms: string[]; 
  lastUpdated: bigint | string; 
};

export type OptedInPlayerList = { 
  players: OptedInPlayer[]; 
  message: string; 
};

export type RunningLiveActivity = { 
  activityId: string; 
  attributesType: string; 
  updatedAt: bigint | string; 
};

export type LiveActivityList = { 
  activities: RunningLiveActivity[]; 
  message: string; 
};

export type ListLiveActivitiesRequestArgs = { 
  playerId: bigint | string; 
};

export type MailCategoryList = { 
  categories: string[]; 
  sampledPlayers: number; 
  message: string; 
};

export type CurrencyGrantResult = { 
  success: boolean; 
  currencyId: string; 
  granted: bigint | string; 
  balance: bigint | string; 
  message: string; 
};

export type AddCurrencyRequestArgs = { 
  currencyId: string; 
  amount: bigint | string; 
};

export type EmailConfigStatus = { 
  configured: boolean; 
  missingKeys: string[]; 
  invalidReason: string; 
  summary: string; 
  probe: string; 
  secretsReadable: boolean; 
  secretsError: string; 
  message: string; 
};

export type OfferAmount = { 
  type: string; 
  symbol: string; 
  amount: bigint | string; 
  title: string; 
  imageUrl: string; 
  properties: Record<string, string>; 
};

export type OfferItem = { 
  offerId: string; 
  title: string; 
  description: string; 
  imageUrl: string; 
  cost: OfferAmount[]; 
  rewards: OfferAmount[]; 
  priceLabel: string; 
  tags: string[]; 
  properties: Record<string, string>; 
};

export type JourneyOfferCatalogResponse = { 
  offers: OfferItem[]; 
  nextCursor: string; 
  properties: Record<string, string>; 
};

export type JourneyOfferQuery = { 
  search: string; 
  tags: string[]; 
  limit: number; 
  cursor: string; 
};

export type ListOffersRequestArgs = { 
  query: JourneyOfferQuery; 
};

export type VipTier = { 
  id: string; 
  name: string; 
  rule: string; 
  segmentId: string; 
};

export type VipManagementSettings = { 
  globalSegmentId: string; 
  tiers: VipTier[]; 
};

export type ManagementEnsureVipSegmentsRequestArgs = { 
  realmIds: string[]; 
};

export type ManagementSaveTierRequestArgs = { 
  tierId: string; 
  name: string; 
  rule: string; 
};

export type ManagementDeleteTierRequestArgs = { 
  tierId: string; 
};

export type ManagementRecreateGlobalSegmentRequestArgs = { 
  realmIds: string[]; 
};

export type MilestoneInfo = { 
  id: string; 
  name: string; 
  description: string; 
  headerColor: string; 
  iconSize: string; 
};

export type GetMilestoneInfoRequestArgs = { 
  milestoneId: string; 
};

export type DockedInfo = { 
  id: string; 
  label: string; 
  value: string; 
  change: string; 
  tone: string; 
  spark: number[]; 
};

export type DockedInfoListResponse = { 
  items: DockedInfo[]; 
};

export type StringListResponse = { 
  items: string[]; 
};

export type VipAgentTierSegment = { 
  tierId: string; 
  segmentId: string; 
};

export type VipAgent = { 
  id: string; 
  accountId: string; 
  segmentId: string; 
  name: string; 
  avatar: string; 
  tierSegments: VipAgentTierSegment[]; 
};

export type VipAgentListResponse = { 
  items: VipAgent[]; 
};

export type ManagementCreateAgentRequestArgs = { 
  accountId: string; 
  email: string; 
};

export type ManagementSetAgentAccountRequestArgs = { 
  agentId: string; 
  accountId: string; 
  email: string; 
};

export type RealmGamerTags = { 
  realmId: string; 
  gamerTags: (bigint | string)[]; 
};

export type ManagementAssignPlayerRequestArgs = { 
  agentId: string; 
  realms: RealmGamerTags[]; 
};

export type ManagementRemovePlayerRequestArgs = { 
  agentId: string; 
  realms: RealmGamerTags[]; 
};

export type ManagementDeleteAgentRequestArgs = { 
  agentId: string; 
  realmIds: string[]; 
};

export type OutreachRow = { 
  id: string; 
  metric: string; 
  lastDay: string; 
  lastMonth: string; 
};

export type OutreachRowListResponse = { 
  items: OutreachRow[]; 
};

export type ManagementGetAgentOutreachRequestArgs = { 
  agentId: string; 
};

export type VipAlert = { 
  id: string; 
  title: string; 
  time: string; 
  severity: string; 
  agent: string; 
};

export type VipAlertListResponse = { 
  items: VipAlert[]; 
};

export type VipTicket = { 
  id: string; 
  player: string; 
  playerAgent: string; 
  assignedTo: string; 
  lastUpdate: string; 
  description: string; 
  status: string; 
};

export type VipTicketListResponse = { 
  items: VipTicket[]; 
};

export type VipAutomation = { 
  id: string; 
  name: string; 
  creator: string; 
  status: string; 
};

export type VipAutomationListResponse = { 
  items: VipAutomation[]; 
};

export type AgentGetDockedInfoCatalogRequestArgs = { 
  agentName: string; 
};

export type AgentGetAlertsRequestArgs = { 
  agentName: string; 
};

export type AgentGetTicketsRequestArgs = { 
  agentName: string; 
};

export type AgentGetAutomationsRequestArgs = { 
  agentName: string; 
};

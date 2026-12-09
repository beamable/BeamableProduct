import { afterAll, describe, expect, it, vi } from 'vitest';
import { MockBeamWebSocket } from '../network/websocket/MockBeamWebSocket';
import { TokenStorage, type TokenData } from '@/platform/types/TokenStorage';

vi.mock('@/network/websocket/BeamWebSocket', () => ({
  BeamWebSocket: MockBeamWebSocket,
}));

// Like ReactNativeTokenStorage: each instance caches what one shared store held when it hydrated.
const persisted: TokenData = {
  accessToken: null,
  refreshToken: null,
  expiresIn: null,
};
class CachingTokenStorage extends TokenStorage {
  async hydrate() {
    Object.assign(this, persisted);
  }
  async getTokenData(): Promise<TokenData> {
    return {
      accessToken: this.accessToken,
      refreshToken: this.refreshToken,
      expiresIn: this.expiresIn,
    };
  }
  async setTokenData(data: Partial<TokenData>) {
    Object.assign(this, data);
    Object.assign(persisted, data);
    return this;
  }
  async clear() {}
  dispose() {}
}

vi.mock('@/defaults', () => ({
  defaultTokenStorage: () => new CachingTokenStorage(),
  defaultContentStorage: async () => ({}),
  readConfig: async () => ({ cid: 'cid', pid: 'pid' }),
  saveConfig: async () => {},
}));

import { Beam } from '@/core/Beam';
import { AccountService } from '@/services/AccountService';
import { AuthService } from '@/services/AuthService';
import { ContentService } from '@/services/ContentService';

const token = (access: string) => ({
  access_token: access,
  refresh_token: `${access}-refresh`,
  expires_in: String(2 * 86_400_000), // under a day counts as expired and refreshes over the network
  token_type: 'token',
});

describe('Beam.refresh', () => {
  vi.spyOn(AuthService.prototype, 'loginAsGuest').mockResolvedValue(
    token('first'),
  );
  vi.spyOn(AccountService.prototype, 'current').mockResolvedValue({
    id: 'player',
    deviceIds: [],
    scopes: [],
    thirdPartyAppAssociations: [],
  });
  vi.spyOn(
    ContentService.prototype,
    'syncContentManifests',
  ).mockResolvedValue();

  afterAll(() => {
    vi.restoreAllMocks();
  });

  it('keeps services registered before it on the newest token, past the first refresh', async () => {
    const beam = await Beam.init({
      cid: 'cid',
      pid: 'pid',
      realtime: { enabled: false },
    });
    beam.use(AccountService);
    const account = beam.account as unknown as {
      requester: { tokenStorage: TokenStorage };
    };

    await beam.refresh(token('second'));
    await beam.refresh(token('third'));

    expect(
      (await account.requester.tokenStorage.getTokenData()).accessToken,
    ).toBe('third');
    expect(beam.account).toBe(account);
  });
});

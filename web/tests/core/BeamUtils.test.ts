import { describe, expect, it, vi } from 'vitest';
import { createStandaloneRequester, saveToken } from '@/core/BeamUtils';
import type { TokenStorage } from '@/platform/types/TokenStorage';
import type { TokenResponse } from '@/__generated__/schemas';

describe('saveToken()', () => {
  describe('saveToken', () => {
    it('calls setTokenData on storage with access, refresh, and expiresIn', async () => {
      const tokenResponse: TokenResponse = {
        expires_in: '123',
        token_type: 'Bearer',
        access_token: 'access-token',
        refresh_token: 'refresh-token',
        scopes: [],
      };
      const storage: TokenStorage = {
        setTokenData: vi.fn().mockResolvedValue(undefined),
      } as unknown as TokenStorage;

      await saveToken(storage, tokenResponse);

      expect(storage.setTokenData).toHaveBeenCalledWith(
        expect.objectContaining({
          accessToken: 'access-token',
          refreshToken: 'refresh-token',
        }),
      );
    });
  });
});

describe('createStandaloneRequester()', () => {
  it('aborts a request after the given timeout instead of the default', async () => {
    const fetchMock = vi.fn(
      (_url: unknown, init?: RequestInit) =>
        new Promise<Response>((_resolve, reject) => {
          init?.signal?.addEventListener('abort', () => {
            const err = new Error('aborted');
            err.name = 'AbortError';
            reject(err);
          });
        }),
    );
    vi.stubGlobal('fetch', fetchMock);
    vi.useFakeTimers();
    try {
      const requester = createStandaloneRequester({
        cid: '123',
        pid: 'DE_1',
        timeout: 60_000,
        tokenStorage: {} as unknown as TokenStorage,
      });
      let outcome = 'pending';
      const call = requester
        .request({ url: '/slow' })
        .catch((e: Error) => {
          outcome = e.message;
        });

      await vi.advanceTimersByTimeAsync(59_000);
      expect(outcome).toBe('pending');
      await vi.advanceTimersByTimeAsync(1_000);
      await call;
      expect(outcome).toMatch(/timed out after 60000ms/);
    } finally {
      vi.useRealTimers();
      vi.unstubAllGlobals();
    }
  });
});

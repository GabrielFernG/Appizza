import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AdminEstablishmentApi } from './adminEstablishmentApi'
const auth = { token: 'token' } as never
describe('AdminEstablishmentApi', () => {
  beforeEach(() => vi.unstubAllGlobals())
  it('reads the tenant-scoped establishment contract without write methods', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ establishment: { id: 'e1' }, address: null, businessHours: [], settings: [] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    await new AdminEstablishmentApi(auth, '/api/v1').get()
    expect(fetchMock).toHaveBeenCalledWith('/api/v1/operations/establishment', { headers: { Authorization: 'Bearer token' } })
    expect(fetchMock.mock.calls[0][1].method).toBeUndefined()
  })
  it('propagates ProblemDetails failures', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: 'Forbidden' }), { status: 403 })))
    await expect(new AdminEstablishmentApi(auth, '/api/v1').get()).rejects.toBeDefined()
  })
})

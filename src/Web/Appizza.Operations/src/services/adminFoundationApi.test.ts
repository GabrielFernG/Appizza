import { afterEach, describe, expect, it, vi } from 'vitest'
import { AuthContext } from './auth'
import { AdminFoundationApi } from './adminFoundationApi'

afterEach(() => vi.unstubAllGlobals())

describe('AdminFoundationApi', () => {
  it('requests users with the authenticated admin context', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify([{ id: 'u1', name: 'Admin', login: 'admin', status: 'active', roles: ['admin'] }]), { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    await expect(new AdminFoundationApi(new AuthContext(), '/api/v1').getUsers()).resolves.toHaveLength(1)
    expect(fetchMock).toHaveBeenCalledWith('/api/v1/operations/users', expect.objectContaining({ headers: expect.any(Object) }))
  })

  it('passes date filters and propagates ProblemDetails for reporting', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: 'Forbidden', errorCode: 'INSUFFICIENT_PERMISSION' }), { status: 403 }))
    vi.stubGlobal('fetch', fetchMock)
    await expect(new AdminFoundationApi(new AuthContext(), '/api/v1').getReportingSummary('2026-01-01', '2026-01-31')).rejects.toMatchObject({ problem: { errorCode: 'INSUFFICIENT_PERMISSION' } })
    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/operations/reporting/summary?from=2026-01-01&to=2026-01-31')
  })

  it('updates a custom role with the selected permission ids and optimistic version', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    await new AdminFoundationApi(new AuthContext(), '/api/v1').updateRole('r1', {
      name: 'Supervisor', description: 'Operação', permissionIds: ['p1', 'p2'], version: '42'
    })
    expect(fetchMock).toHaveBeenCalledWith('/api/v1/operations/roles/r1', expect.objectContaining({
      method: 'PUT', body: JSON.stringify({ name: 'Supervisor', description: 'Operação', permissionIds: ['p1', 'p2'], version: '42' })
    }))
  })
})

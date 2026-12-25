import { describe, expect, it, vi } from 'vitest'
import { AuthContext } from './auth'
import { AdminDevicesTablesApi } from './adminDevicesTablesApi'

describe('AdminDevicesTablesApi', () => {
  it('reads devices and tables through the certified endpoints', async () => {
    const fetchMock = vi.fn().mockImplementation((url: string) => new Response(JSON.stringify(url.endsWith('/devices') ? [{ id: 'd1', name: 'Tablet', activeBinding: null }] : [{ id: 't1', name: 'Mesa 1', sector: null, activeDeviceBinding: null }]), { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    const api = new AdminDevicesTablesApi(new AuthContext(), '/api/v1')
    await expect(api.getDevices()).resolves.toHaveLength(1)
    await expect(api.getTables()).resolves.toHaveLength(1)
    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/operations/devices')
    expect(fetchMock.mock.calls[1][0]).toBe('/api/v1/operations/tables')
  })
  it('propagates ProblemDetails', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: 'Forbidden', errorCode: 'INSUFFICIENT_PERMISSION' }), { status: 403 })))
    await expect(new AdminDevicesTablesApi(new AuthContext(), '/api/v1').getTables()).rejects.toMatchObject({ problem: { errorCode: 'INSUFFICIENT_PERMISSION' } })
  })
  it('uses candidate, bind and unbind contracts without tenant payloads', async () => {
    const fetchMock = vi.fn().mockImplementation((url: string) => url.includes('available-tables') ? new Response(JSON.stringify({ tables: [{ id: 't1', name: 'Mesa 1' }] }), { status: 200 }) : new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    const api = new AdminDevicesTablesApi(new AuthContext(), '/api/v1'); await expect(api.getAvailableTables()).resolves.toHaveLength(1); await api.bindDeviceToTable('d1', 't1'); await api.unbindDevice('d1')
    expect(fetchMock.mock.calls[0][0]).toContain('/table-devices/configuration/available-tables'); expect(JSON.parse(fetchMock.mock.calls[1][1].body)).toEqual({ tableId: 't1' }); expect(fetchMock.mock.calls[2][0]).toContain('/operations/table-devices/d1/unbind')
  })
})

import type { AuthContext } from './auth'
import { parseProblem } from './problemDetails'

export interface AdminDeviceBinding { bindingId: string; tableId: string; tableName: string; tableInternalCode: string | null; boundAt: string; version: number }
export interface AdminDevice { id: string; name: string; deviceType: string; platform: string; model: string | null; appVersion: string; status: string; lastSeenAt: string | null; activeBinding: AdminDeviceBinding | null }
export interface AdminSector { id: string; name: string; displayOrder: number; status: string }
export interface AdminTableBinding { bindingId: string; deviceId: string; deviceName: string; deviceStatus: string; boundAt: string; version: number }
export interface AdminTable { id: string; name: string; internalCode: string | null; capacity: number | null; status: string; displayOrder: number; sector: AdminSector | null; activeDeviceBinding: AdminTableBinding | null }
export interface AvailableTable { id: string; name: string; sectorName: string | null; canBindAnotherDevice: boolean }

export class AdminDevicesTablesApi {
  constructor(private readonly auth: AuthContext, private readonly baseUrl = `${import.meta.env.VITE_APPIZZA_API_URL ?? ''}/api/v1`) {}
  private async get<T>(path: string): Promise<T> {
    const response = await fetch(`${this.baseUrl}${path}`, { headers: { Authorization: `Bearer ${this.auth.token ?? ''}` } })
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as T
  }
  getDevices(): Promise<AdminDevice[]> { return this.get('/operations/devices') }
  getTables(): Promise<AdminTable[]> { return this.get('/operations/tables') }
  async getAvailableTables(): Promise<AvailableTable[]> { return (await this.get<{ tables: AvailableTable[] }>('/table-devices/configuration/available-tables')).tables }
  async bindDeviceToTable(deviceId: string, tableId: string): Promise<void> {
    const response = await fetch(`${this.baseUrl}/operations/table-devices/${encodeURIComponent(deviceId)}/bind`, { method: 'POST', headers: { Authorization: `Bearer ${this.auth.token ?? ''}`, 'Content-Type': 'application/json' }, body: JSON.stringify({ tableId }) })
    if (!response.ok) throw await parseProblem(response)
  }
  async unbindDevice(deviceId: string): Promise<void> {
    const response = await fetch(`${this.baseUrl}/operations/table-devices/${encodeURIComponent(deviceId)}/unbind`, { method: 'POST', headers: { Authorization: `Bearer ${this.auth.token ?? ''}` } })
    if (!response.ok) throw await parseProblem(response)
  }
}

import type { AuthContext } from './auth'
import { parseProblem } from './problemDetails'

export interface AdminEstablishmentSetting { key: string; valueType: string; value: string | number | boolean | null; version: number }
export interface AdminEstablishment {
  establishment: { id: string; publicCode: string; legalName: string | null; tradeName: string; taxIdentifier: string | null; timezone: string; currencyCode: string; status: string; version: number }
  address: { id: string; street: string; number: string | null; complement: string | null; district: string | null; city: string; state: string; postalCode: string | null; countryCode: string } | null
  businessHours: { id: string; dayOfWeek: number; openingTime: string; closingTime: string; active: boolean; displayOrder: number }[]
  settings: AdminEstablishmentSetting[]
}

export class AdminEstablishmentApi {
  constructor(private readonly auth: AuthContext, private readonly baseUrl = `${import.meta.env.VITE_APPIZZA_API_URL ?? ''}/api/v1`) {}
  async get(): Promise<AdminEstablishment> {
    const response = await fetch(`${this.baseUrl}/operations/establishment`, { headers: { Authorization: `Bearer ${this.auth.token ?? ''}` } })
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as AdminEstablishment
  }
  async updateSetting(key: string, value: string, version?: number): Promise<void> {
    const response = await fetch(`${this.baseUrl}/operations/establishment/settings/${encodeURIComponent(key)}`, { method: 'PUT', headers: { Authorization: `Bearer ${this.auth.token ?? ''}`, 'Content-Type': 'application/json' }, body: JSON.stringify({ value, version }) })
    if (!response.ok) throw await parseProblem(response)
  }
}

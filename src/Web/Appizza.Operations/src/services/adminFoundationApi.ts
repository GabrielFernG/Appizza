import type { AuthContext } from './auth'
import { parseProblem } from './problemDetails'

export interface AdminUser {
  id: string
  name: string
  email: string | null
  login: string
  status: string
  roles: string[]
}

export interface ReportingSummary {
  from: string
  to: string
  consistency: string
  orderedGross: number
  discounts: number
  orderNet: number
  approvedPayments: number
  refunded: number
  netCollected: number
}

export class AdminFoundationApi {
  private readonly baseUrl: string

  constructor(private readonly auth: AuthContext, baseUrl = `${import.meta.env.VITE_APPIZZA_API_URL ?? ''}/api/v1`) {
    this.baseUrl = baseUrl
  }

  private async request<T>(path: string): Promise<T> {
    const response = await fetch(`${this.baseUrl}${path}`, {
      headers: { Authorization: `Bearer ${this.auth.token ?? ''}` },
    })
    if (!response.ok) throw await parseProblem(response)
    return await response.json() as T
  }

  getUsers(): Promise<AdminUser[]> {
    return this.request<AdminUser[]>('/operations/users')
  }

  getReportingSummary(from?: string, to?: string): Promise<ReportingSummary> {
    const params = new URLSearchParams()
    if (from) params.set('from', from)
    if (to) params.set('to', to)
    const query = params.toString()
    return this.request<ReportingSummary>(`/operations/reporting/summary${query ? `?${query}` : ''}`)
  }
}

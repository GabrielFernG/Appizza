import type { AuthContext } from './auth'
import { parseProblem } from './problemDetails'

export interface AdminUser {
  id: string
  name: string
  email: string | null
  login: string
  status: string
  roles: string[]
  version?: number
}
export interface AdminRole { id: string; name: string; description: string | null; status: string; isSystemRole: boolean; version: number; permissionIds: string[] }
export interface AdminPermission { id: string; code: string; description: string | null }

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
  getRoles(): Promise<AdminRole[]> { return this.request<AdminRole[]>('/operations/roles') }
  getPermissions(): Promise<AdminPermission[]> { return this.request<AdminPermission[]>('/operations/permissions') }
  async createUser(payload: { name: string; login: string; password: string; email?: string; phone?: string; roleId?: string }): Promise<void> { await this.mutate('/operations/users', 'POST', payload) }
  async updateUser(id: string, payload: { name: string; email?: string; phone?: string; version: number }): Promise<void> { await this.mutate(`/operations/users/${id}`, 'PUT', payload) }
  async changeUserStatus(id: string, status: string, version: number): Promise<void> { await this.mutate(`/operations/users/${id}/status`, 'POST', { status, version }) }
  async resetPassword(id: string, password: string, version: number): Promise<void> { await this.mutate(`/operations/users/${id}/password`, 'POST', { password, version }) }
  async assignRole(id: string, roleId: string): Promise<void> { await this.mutate(`/operations/users/${id}/roles`, 'POST', { roleId }) }
  async revokeRole(id: string, roleId: string): Promise<void> { await this.mutate(`/operations/users/${id}/roles/${roleId}`, 'DELETE') }
  async createRole(payload: { name: string; description?: string; permissionIds: string[] }): Promise<void> { await this.mutate('/operations/roles', 'POST', payload) }
  async updateRole(id: string, payload: { name: string; description?: string; permissionIds: string[]; version: number }): Promise<void> { await this.mutate(`/operations/roles/${id}`, 'PUT', payload) }
  private async mutate(path: string, method: string, body?: unknown): Promise<void> { const response = await fetch(`${this.baseUrl}${path}`, { method, headers: { Authorization: `Bearer ${this.auth.token ?? ''}`, ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) }); if (!response.ok) throw await parseProblem(response) }

  getReportingSummary(from?: string, to?: string): Promise<ReportingSummary> {
    const params = new URLSearchParams()
    if (from) params.set('from', from)
    if (to) params.set('to', to)
    const query = params.toString()
    return this.request<ReportingSummary>(`/operations/reporting/summary${query ? `?${query}` : ''}`)
  }
}

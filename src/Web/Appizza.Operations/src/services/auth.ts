export interface CurrentUser {
  id: string
  name: string
  establishmentId: string
  permissions: string[]
}

export function hasPermission(user: CurrentUser | null, permission: string): boolean {
  return user?.permissions.includes(permission) ?? false
}

export class AuthContext {
  private current: CurrentUser | null = null
  constructor(private readonly tokenStore: Storage = sessionStorage) {}
  get token(): string | null { return this.tokenStore.getItem('appizza.accessToken') }
  set token(value: string | null) {
    if (value) this.tokenStore.setItem('appizza.accessToken', value)
    else this.tokenStore.removeItem('appizza.accessToken')
  }
  get user(): CurrentUser | null { return this.current }
  set user(value: CurrentUser | null) { this.current = value }
  has(permission: string): boolean { return hasPermission(this.current, permission) }
  async loadCurrentUser(baseUrl = `${import.meta.env.VITE_APPIZZA_API_URL ?? ''}/api/v1`): Promise<CurrentUser> {
    const response = await fetch(`${baseUrl}/auth/me`, { headers: { Authorization: `Bearer ${this.token ?? ''}` } })
    if (!response.ok) throw new Error(`AUTH_${response.status}`)
    const user = await response.json() as CurrentUser
    this.current = user
    return user
  }
}

export const appAuth = new AuthContext()

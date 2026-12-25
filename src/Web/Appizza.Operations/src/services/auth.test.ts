import { describe, expect, it } from 'vitest'
import { hasPermission, type CurrentUser } from './auth'

const user: CurrentUser = { id: 'u1', name: 'Admin', establishmentId: 'e1', permissions: ['catalog.read'] }

describe('admin permission foundation', () => {
  it('allows an explicitly granted permission only', () => {
    expect(hasPermission(user, 'catalog.read')).toBe(true)
    expect(hasPermission(user, 'catalog.write')).toBe(false)
    expect(hasPermission(null, 'catalog.read')).toBe(false)
  })
})

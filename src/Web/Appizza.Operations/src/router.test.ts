import { describe, expect, it } from 'vitest'
import { router } from './router'

describe('admin route foundation', () => {
  it('defines a guarded admin catalog child route', () => {
    const admin = router.getRoutes().find(route => route.path === '/admin')
    const catalog = router.getRoutes().find(route => route.name === 'admin-catalog')
    expect(admin).toBeDefined()
    expect(catalog?.meta.requiredPermission).toBe('catalog.read')
  })
  it('defines guarded devices and tables routes', () => {
    expect(router.getRoutes().find(route => route.name === 'admin-devices')?.meta.requiredPermission).toBe('devices.view')
    expect(router.getRoutes().find(route => route.name === 'admin-tables')?.meta.requiredPermission).toBe('tables.view')
  })
  it('defines the guarded establishment read route', () => {
    expect(router.getRoutes().find(route => route.name === 'admin-establishment')?.meta.requiredPermission).toBe('establishments.view')
  })
})

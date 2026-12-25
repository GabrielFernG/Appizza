import { describe, expect, it, vi } from 'vitest'
import { AuthContext } from './auth'
import { CatalogApi } from './catalogApi'

describe('CatalogApi', () => {
  it('reads categories, products and variants with the shared bearer token', async () => {
    const fetchMock = vi.fn().mockImplementation((url: string) => new Response(JSON.stringify(url.includes('categories') ? [{ id: 'c1', name: 'Pizzas' }] : url.includes('products') ? [{ id: 'p1', name: 'Margherita' }] : [{ id: 'v1', productId: 'p1', name: 'Grande' }]), { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    const storage = { getItem: () => 'token', setItem: () => undefined, removeItem: () => undefined, clear: () => undefined, key: () => null, length: 0 } as Storage
    const api = new CatalogApi(new AuthContext(storage), '/api/v1')
    await expect(api.getCategories()).resolves.toHaveLength(1)
    await expect(api.getProducts()).resolves.toHaveLength(1)
    await expect(api.getVariants()).resolves.toHaveLength(1)
    expect(fetchMock.mock.calls.every(([, init]) => init.headers.Authorization === 'Bearer token')).toBe(true)
  })
  it('changes product and variant availability with idempotency keys', async () => {
    const fetchMock = vi.fn().mockImplementation(() => new Response(JSON.stringify({ changed: true, explicitAvailable: false, effectiveAvailable: false, availabilityVersion: 2 }), { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    const api = new CatalogApi(new AuthContext(), '/api/v1')
    await api.changeProductAvailability('p1', false, 'key-product')
    await api.changeVariantAvailability('v1', true, 'key-variant')
    expect(fetchMock.mock.calls[0][0]).toContain('/availability/products/p1/change')
    expect(fetchMock.mock.calls[0][1].headers['Idempotency-Key']).toBe('key-product')
    expect(JSON.parse(fetchMock.mock.calls[0][1].body).available).toBe(false)
    expect(fetchMock.mock.calls[1][0]).toContain('/availability/variants/v1/change')
  })
  it('surfaces ProblemDetails from availability mutations', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: 'Conflict', errorCode: 'CONFLICT' }), { status: 409 })))
    await expect(new CatalogApi(new AuthContext(), '/api/v1').changeProductAvailability('p1', false, 'key')).rejects.toMatchObject({ problem: { errorCode: 'CONFLICT' } })
  })
  it('reads, validates and publishes with the approved contracts', async () => {
    const fetchMock = vi.fn().mockImplementation((url: string) => new Response(JSON.stringify(url.endsWith('/publication') ? { id: 'r1', catalogVersion: 3, publishedAt: '2026-09-23T00:00:00Z', semanticHash: 'hash', availabilityVersion: 4 } : url.endsWith('/validate') ? { valid: false, errors: ['PRODUCT_INVALID'] } : { catalogRevisionId: 'r2', catalogVersion: 4, semanticHash: 'hash2', publishedAt: '2026-09-23T00:00:00Z' }), { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    const api = new CatalogApi(new AuthContext(), '/api/v1')
    await expect(api.getPublication()).resolves.toMatchObject({ catalogVersion: 3 })
    await expect(api.validateCatalog()).resolves.toEqual({ valid: false, errors: ['PRODUCT_INVALID'] })
    await expect(api.publishCatalog('publish-key')).resolves.toMatchObject({ catalogRevisionId: 'r2' })
    expect(fetchMock.mock.calls[2][1].headers['Idempotency-Key']).toBe('publish-key')
  })
})

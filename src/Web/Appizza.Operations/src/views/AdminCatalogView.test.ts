import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import AdminCatalogView from './AdminCatalogView.vue'
import { appAuth } from '../services/auth'

const stubs = {
  'v-container': { template: '<div><slot /></div>' }, 'v-row': { template: '<div><slot /></div>' }, 'v-col': { template: '<div><slot /></div>' },
  'v-card': { template: '<section><slot /></section>' }, 'v-card-title': { template: '<h2><slot /></h2>' }, 'v-card-text': { template: '<div><slot /></div>' },
  'v-list': { template: '<div><slot /></div>' }, 'v-list-item': { props: ['title', 'subtitle'], template: '<div>{{ title }} {{ subtitle }}<slot name="append" /></div>' },
  'v-chip': { props: ['color'], template: '<span><slot /></span>' }, 'v-progress-linear': true,
  'v-btn': { props: { loading: Boolean }, emits: ['click'], template: '<button @click="$emit(\'click\')"><slot /></button>' },
  'v-alert': { template: '<div><slot /><slot name="append" /></div>' },
}
const response = (value: unknown) => new Response(JSON.stringify(value), { status: 200 })
const category = { id: 'c1', parentCategoryId: null, name: 'Pizzas', description: null, displayOrder: 1, status: 'active', version: 1 }
const product = { id: 'p1', productType: 'simple', name: 'Margherita', shortName: null, description: null, internalCode: null, primaryCategoryId: 'c1', status: 'active', displayOrder: 1, requiresProduction: true, allowsNotes: true, maximumNoteLength: null, version: 1 }

describe('AdminCatalogView', () => {
  it('loads and renders categories, products and variant summaries', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation((url: string) => {
      const value = url.includes('availability') ? { availabilityVersion: 1, ingredients: [], products: [{ productId: 'p1', explicitlyAvailable: true, effectivelyAvailable: true, version: 1 }], variants: [{ productVariantId: 'v1', explicitlyAvailable: true, effectivelyAvailable: true, version: 1 }] } : url.includes('categories') ? [category] : url.includes('products') && !url.includes('product-variants') ? [product] : [{ id: 'v1', productId: 'p1', name: 'Grande', basePrice: 40, status: 'active' }]
      return Promise.resolve(response(value))
    }))
    const wrapper = mount(AdminCatalogView, { global: { stubs } }); await flushPromises()
    expect(wrapper.text()).toContain('Pizzas'); expect(wrapper.text()).toContain('Margherita'); expect(wrapper.text()).toContain('1 variante(s)'); expect(wrapper.text()).toContain('Disponível')
  })
  it('renders explicit empty states without mutation controls', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation((url: string) => Promise.resolve(response(url.includes('availability') ? { availabilityVersion: 0, ingredients: [], products: [], variants: [] } : []))))
    const wrapper = mount(AdminCatalogView, { global: { stubs } }); await flushPromises()
    expect(wrapper.text()).toContain('Nenhuma categoria cadastrada.'); expect(wrapper.text()).toContain('Nenhum produto cadastrado.'); expect(wrapper.text()).not.toContain('Criar')
  })
  it('renders an API error and retries through GET', async () => {
    const fetchMock = vi.fn().mockImplementationOnce(() => Promise.resolve(new Response('', { status: 503 }))).mockImplementation((url: string) => Promise.resolve(response(url.includes('availability') ? { availabilityVersion: 0, ingredients: [], products: [], variants: [] } : [])))
    vi.stubGlobal('fetch', fetchMock)
    const wrapper = mount(AdminCatalogView, { global: { stubs } }); await flushPromises(); expect(wrapper.text()).toContain('Não foi possível carregar o catálogo.')
    await wrapper.find('button').trigger('click'); await flushPromises(); expect(fetchMock).toHaveBeenCalledTimes(10)
  })
  it('keeps availability read-only without manage permission', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation((url: string) => Promise.resolve(response(url.includes('availability') ? { availabilityVersion: 1, ingredients: [], products: [{ productId: 'p1', explicitlyAvailable: true, effectivelyAvailable: true, version: 1 }], variants: [] } : url.includes('categories') ? [category] : url.includes('products') && !url.includes('product-variants') ? [product] : []))))
    const wrapper = mount(AdminCatalogView, { global: { stubs } }); await flushPromises()
    expect(wrapper.findAll('button').some(button => button.text().includes('Disponível'))).toBe(false)
    expect(wrapper.text()).toContain('Disponível')
  })
  it('validates without publishing and exposes publish only with permission', async () => {
    appAuth.user = { id: 'u1', name: 'Admin', establishmentId: 'e1', permissions: ['catalog.read', 'catalog.publish'] }
    const fetchMock = vi.fn().mockImplementation((url: string, init?: RequestInit) => {
      if (url.includes('/publication')) return Promise.resolve(new Response('', { status: 404 }))
      if (url.includes('/validate')) return Promise.resolve(response({ valid: true, errors: [] }))
      if (url.includes('/availability')) return Promise.resolve(response({ availabilityVersion: 0, ingredients: [], products: [], variants: [] }))
      if (init?.method === 'POST' && url.includes('/publish')) return Promise.resolve(response({ catalogRevisionId: 'r1', catalogVersion: 1, semanticHash: 'h', publishedAt: 'now' }))
      return Promise.resolve(response([]))
    })
    vi.stubGlobal('fetch', fetchMock); vi.stubGlobal('confirm', vi.fn().mockReturnValue(false))
    const wrapper = mount(AdminCatalogView, { global: { stubs } }); await flushPromises()
    const validateButton = wrapper.findAll('button').find(button => button.text().includes('Validar'))
    expect(validateButton).toBeDefined(); await validateButton?.trigger('click'); await flushPromises()
    expect(wrapper.text()).toContain('Catálogo válido para publicação.'); expect(fetchMock.mock.calls.some(([url, init]) => url.includes('/publish') || init?.method === 'POST' && url.includes('/publish'))).toBe(false)
    appAuth.user = null
  })
})

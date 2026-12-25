import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import AdminDevicesTablesView from './AdminDevicesTablesView.vue'

const stubs = {
  'v-row': { template: '<div><slot /></div>' }, 'v-col': { template: '<div><slot /></div>' }, 'v-card': { template: '<section><slot /></section>' },
  'v-card-title': { template: '<h2><slot /></h2>' }, 'v-card-text': { template: '<div><slot /></div>' }, 'v-list': { template: '<div><slot /></div>' },
  'v-list-item': { template: '<div><slot /></div>' }, 'v-list-item-title': { template: '<div><slot /></div>' }, 'v-list-item-subtitle': { template: '<div><slot /></div>' }, 'v-progress-linear': true, 'v-alert': { template: '<div><slot /></div>' },
  'v-btn': { template: '<button @click="$emit(\'click\')"><slot /></button>' }, 'v-chip': { template: '<span><slot /></span>' }, 'v-spacer': { template: '<span />' }, 'v-dialog': { template: '<div v-if="modelValue"><slot /></div>', props: ['modelValue'] }, 'v-card-actions': { template: '<div><slot /></div>' },
}

const response = (value: unknown) => new Response(JSON.stringify(value), { status: 200 })
const devices = [{ id: 'd1', name: 'Tablet 1', status: 'active', lastSeenAt: '2026-09-24T10:00:00Z', activeBinding: { tableName: 'Mesa 1' } }, { id: 'd2', name: 'Tablet 2', status: 'blocked', lastSeenAt: null, activeBinding: null }]
const tables = [{ id: 't1', name: 'Mesa 1', status: 'available', sector: { name: 'Salão' }, activeDeviceBinding: { deviceName: 'Tablet 1' } }, { id: 't2', name: 'Mesa 2', status: 'inactive', sector: null, activeDeviceBinding: null }]
const requestUrl = (input: RequestInfo | URL) => typeof input === 'string' ? input : input instanceof Request ? input.url : input.toString()

describe('AdminDevicesTablesView', () => {
  beforeEach(() => { vi.unstubAllGlobals(); vi.clearAllMocks() })
  it('renders independent device and table data including relationships', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation((input: RequestInfo | URL) => Promise.resolve(response(requestUrl(input).endsWith('/devices') ? devices : tables))))
    const wrapper = mount(AdminDevicesTablesView, { global: { stubs } }); await flushPromises()
    expect(wrapper.text()).toContain('Tablet 1'); expect(wrapper.text()).toContain('Mesa 1'); expect(wrapper.text()).toContain('Salão'); expect(wrapper.text()).toContain('Sem setor'); expect(wrapper.text()).toContain('Sem mesa vinculada')
  })
  it('keeps successful data visible when the other endpoint fails and supports retry', async () => {
    let tablesAttempt = 0
    const fetchMock = vi.fn().mockImplementation((input: RequestInfo | URL) => {
      const url = requestUrl(input)
      if (url.endsWith('/devices')) return Promise.resolve(response(devices))
      tablesAttempt += 1
      return Promise.resolve(tablesAttempt === 1 ? new Response(JSON.stringify({ title: 'Tables unavailable' }), { status: 503 }) : response(tables))
    })
    vi.stubGlobal('fetch', fetchMock)
    const wrapper = mount(AdminDevicesTablesView, { global: { stubs } }); await flushPromises()
    expect(wrapper.text()).toContain('Tablet 1'); expect(wrapper.text()).toContain('Não foi possível carregar as mesas.')
    await wrapper.findAll('button').find(button => button.text().includes('Tentar novamente'))?.trigger('click'); await flushPromises(); expect(wrapper.text()).toContain('Mesa 1')
  })
  it('renders empty states', async () => {
    vi.stubGlobal('fetch', vi.fn().mockImplementation((input: RequestInfo | URL) => Promise.resolve(response(requestUrl(input).endsWith('/devices') || requestUrl(input).endsWith('/tables') ? [] : []))))
    const wrapper = mount(AdminDevicesTablesView, { global: { stubs } }); await flushPromises(); expect(wrapper.text()).toContain('Nenhum device registrado.'); expect(wrapper.text()).toContain('Nenhuma mesa cadastrada.')
  })
})

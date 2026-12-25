import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import AdminEstablishmentView from './AdminEstablishmentView.vue'

const stubs = {
  'v-row': { template: '<div><slot /></div>' }, 'v-col': { template: '<div><slot /></div>' },
  'v-card': { template: '<section><slot /></section>' }, 'v-card-title': { template: '<h2><slot /></h2>' },
  'v-card-text': { template: '<div><slot /></div>' }, 'v-list': { template: '<div><slot /></div>' },
  'v-list-item': { template: '<div><slot /></div>' }, 'v-progress-linear': true,
  'v-alert': { template: '<div><slot /></div>' }, 'v-text-field': { props: ['modelValue'], template: '<input :value="modelValue" />' },
  'v-btn': { emits: ['click'], template: '<button type="button" @click="$emit(\'click\')"><slot /></button>' }, 'v-spacer': true,
}
const payload = { establishment: { id: 'e1', publicCode: 'APP', legalName: null, tradeName: 'Pizzaria', taxIdentifier: null, timezone: 'America/Sao_Paulo', currencyCode: 'BRL', status: 'active', version: 1 }, address: null, businessHours: [], settings: [{ key: 'devices.max_active_table_devices_per_table', valueType: 'integer', value: 2, version: 1 }] }

describe('AdminEstablishmentView', () => {
  beforeEach(() => vi.unstubAllGlobals())
  it('renders establishment data, optional empty states and the settings editor', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify(payload), { status: 200 })))
    const wrapper = mount(AdminEstablishmentView, { global: { stubs } })
    await flushPromises()
    expect(wrapper.text()).toContain('Pizzaria')
    expect(wrapper.text()).toContain('Endereço não cadastrado.')
    expect(wrapper.text()).toContain('devices.max_active_table_devices_per_table')
    expect(wrapper.text()).toContain('Salvar')
  })
  it('renders an API error and supports retry', async () => {
    const fetchMock = vi.fn().mockRejectedValue(new Error('offline'))
    vi.stubGlobal('fetch', fetchMock)
    const wrapper = mount(AdminEstablishmentView, { global: { stubs } })
    await flushPromises()
    expect(fetchMock).toHaveBeenCalledTimes(1)
    expect(wrapper.text()).toContain('Não foi possível carregar o estabelecimento.')
    fetchMock.mockClear()
    await wrapper.findAll('button').find(button => button.text().includes('Tentar novamente'))?.trigger('click')
    await flushPromises()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })
})

import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import AdminEstablishmentView from './AdminEstablishmentView.vue'
const stubs = {
  'v-row': { template: '<div><slot /></div>' }, 'v-col': { template: '<div><slot /></div>' }, 'v-card': { template: '<section><slot /></section>' },
  'v-card-title': { template: '<h2><slot /></h2>' }, 'v-card-text': { template: '<div><slot /></div>' }, 'v-list': { template: '<div><slot /></div>' },
  'v-list-item': { template: '<div><slot /></div>' }, 'v-list-item-title': { template: '<div><slot /></div>' }, 'v-list-item-subtitle': { template: '<div><slot /></div>' },
  'v-progress-linear': true, 'v-alert': { template: '<div><slot /></div>' },
  // Keep the test double's event contract explicit: one native click emits one
  // component click, just like the Vuetify button used by the view.
  'v-btn': { emits: ['click'], template: '<button type="button" @click="$emit(\'click\')"><slot /></button>' }, 'v-spacer': true,
}
const payload = { establishment: { id: 'e1', publicCode: 'APP', legalName: null, tradeName: 'Pizzaria', taxIdentifier: null, timezone: 'America/Sao_Paulo', currencyCode: 'BRL', status: 'active', version: 1 }, address: null, businessHours: [], settings: [{ key: 'devices.max_active_table_devices_per_table', valueType: 'integer', value: 2, updatedAt: '2026-01-01T00:00:00Z' }] }
describe('AdminEstablishmentView', () => {
  beforeEach(() => vi.unstubAllGlobals())
  it('renders read-only establishment data and absent optional values', async () => { vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify(payload), { status: 200 }))); const wrapper = mount(AdminEstablishmentView, { global: { stubs } }); await flushPromises(); expect(wrapper.text()).toContain('Pizzaria'); expect(wrapper.text()).toContain('Endereço não cadastrado.'); expect(wrapper.text()).toContain('devices.max_active_table_devices_per_table'); expect(wrapper.findAll('button').every(button => !/salvar|editar/i.test(button.text()))).toBe(true) })
  it('renders an API error and supports retry', async () => { const fetchMock = vi.fn().mockRejectedValue(new Error('offline')); vi.stubGlobal('fetch', fetchMock); const wrapper = mount(AdminEstablishmentView, { global: { stubs } }); await flushPromises(); expect(fetchMock).toHaveBeenCalledTimes(1); expect(wrapper.text()).toContain('Não foi possível carregar o estabelecimento.'); fetchMock.mockClear(); const retry = wrapper.findAll('button').find(button => button.text().includes('Tentar novamente')); await retry?.trigger('click'); await flushPromises(); expect(fetchMock).toHaveBeenCalledTimes(1) })
})

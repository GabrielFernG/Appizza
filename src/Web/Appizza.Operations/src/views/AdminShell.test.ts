import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import AdminShell from './AdminShell.vue'
import { appAuth } from '../services/auth'

const stubs = { 'v-container': { template: '<div><slot /></div>' }, 'v-card': { template: '<div><slot /></div>' }, 'v-toolbar': { template: '<div><slot /></div>' }, 'v-toolbar-title': { template: '<div><slot /></div>' }, 'v-spacer': true, 'v-divider': true, 'v-layout': { template: '<div><slot /></div>' }, 'v-navigation-drawer': { template: '<nav><slot /></nav>' }, 'v-list': { template: '<div><slot /></div>' }, 'v-list-item': { props: ['title'], template: '<a v-if="title" :href="$attrs.to">{{ title }}</a>' }, 'v-main': { template: '<main><slot /></main>' }, 'v-btn': { template: '<button><slot /></button>' }, 'router-view': true }

describe('AdminShell navigation', () => {
  afterEach(() => { appAuth.user = null })
  it('shows only the modules allowed by the current permissions', () => {
    appAuth.user = { id: 'u1', name: 'Admin', establishmentId: 'e1', permissions: ['devices.view'] }
    const wrapper = mount(AdminShell, { global: { stubs } })
    expect(wrapper.text()).toContain('Devices'); expect(wrapper.text()).not.toContain('Mesas')
    appAuth.user = { id: 'u1', name: 'Admin', establishmentId: 'e1', permissions: ['tables.view'] }
    const second = mount(AdminShell, { global: { stubs } })
    expect(second.text()).toContain('Mesas'); expect(second.text()).not.toContain('Devices')
  })
})

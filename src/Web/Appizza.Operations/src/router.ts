import { createRouter, createWebHistory } from 'vue-router'
import FoundationView from './views/FoundationView.vue'
import KitchenQueueView from './views/KitchenQueueView.vue'
import CommunicationsView from './views/CommunicationsView.vue'
import ClosingPaymentsView from './views/ClosingPaymentsView.vue'
import ClosingSessionsView from './views/ClosingSessionsView.vue'
import AdminShell from './views/AdminShell.vue'
import AdminCatalogView from './views/AdminCatalogView.vue'
import ForbiddenView from './views/ForbiddenView.vue'
import AdminDevicesTablesView from './views/AdminDevicesTablesView.vue'
import AdminEstablishmentView from './views/AdminEstablishmentView.vue'
import AdminUsersView from './views/AdminUsersView.vue'
import AdminReportingView from './views/AdminReportingView.vue'
import { appAuth } from './services/auth'

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', name: 'foundation', component: FoundationView },
    { path: '/kitchen', name: 'kitchen', component: KitchenQueueView },
    { path: '/communications', name: 'communications', component: CommunicationsView },
    { path: '/closing-sessions', name: 'closing-sessions', component: ClosingSessionsView },
    { path: '/closing-payments', name: 'closing-payments', component: ClosingPaymentsView },
    {
      path: '/admin', component: AdminShell, meta: { admin: true },
      children: [
        { path: '', redirect: { name: 'admin-catalog' } },
        { path: 'catalog', name: 'admin-catalog', component: AdminCatalogView, meta: { requiredPermission: 'catalog.read' } },
        { path: 'establishment', name: 'admin-establishment', component: AdminEstablishmentView, meta: { requiredPermission: 'establishments.view' } },
        { path: 'users', name: 'admin-users', component: AdminUsersView, meta: { requiredPermission: 'identity.users.view' } },
        { path: 'reporting', name: 'admin-reporting', component: AdminReportingView, meta: { requiredPermission: 'establishments.view' } },
        { path: 'devices', name: 'admin-devices', component: AdminDevicesTablesView, meta: { requiredPermission: 'devices.view' } },
        { path: 'tables', name: 'admin-tables', component: AdminDevicesTablesView, meta: { requiredPermission: 'tables.view' } },
      ],
    },
    { path: '/forbidden', name: 'forbidden', component: ForbiddenView },
  ],
})

router.beforeEach(async (to) => {
  const requiredPermission = to.meta.requiredPermission as string | undefined
  if (!to.meta.admin && !requiredPermission) return true
  if (!appAuth.token) return { name: 'foundation' }
  try {
    if (!appAuth.user) await appAuth.loadCurrentUser()
  } catch {
    appAuth.user = null
    return { name: 'foundation' }
  }
  return !requiredPermission || appAuth.has(requiredPermission) ? true : { name: 'forbidden' }
})

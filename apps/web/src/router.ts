import { createRouter, createWebHistory } from 'vue-router'
import { useSession, P } from '@/stores/session'

declare module 'vue-router' {
  interface RouteMeta {
    public?: boolean
    permission?: string
    title?: string
  }
}

export const router = createRouter({
  history: createWebHistory(),
  scrollBehavior: () => ({ top: 0 }),
  routes: [
    { path: '/login', name: 'login', component: () => import('@/views/LoginView.vue'), meta: { public: true, title: 'Sign in' } },
    {
      path: '/',
      component: () => import('@/layouts/AppShell.vue'),
      children: [
        { path: '', name: 'dashboard', component: () => import('@/views/DashboardView.vue'), meta: { title: 'Operations' } },
        { path: 'wells', name: 'wells', component: () => import('@/views/WellsView.vue'), meta: { title: 'Wells' } },
        { path: 'wells/:id', name: 'well', component: () => import('@/views/WellDetailView.vue'), meta: { title: 'Well' }, props: true },
        { path: 'work-orders', name: 'work-orders', component: () => import('@/views/WorkOrdersView.vue'), meta: { title: 'Work orders' } },
        { path: 'permits', name: 'permits', component: () => import('@/views/PermitsView.vue'), meta: { title: 'Permits to work' } },
        { path: 'hse', name: 'hse', component: () => import('@/views/HseView.vue'), meta: { title: 'HSE' } },
        { path: 'emissions', name: 'emissions', component: () => import('@/views/EmissionsView.vue'), meta: { title: 'Emissions' } },
        { path: 'admin', name: 'admin', component: () => import('@/views/AdminView.vue'), meta: { title: 'Users & roles', permission: P.viewAudit } },
      ],
    },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})

router.beforeEach(async (to) => {
  const session = useSession()
  if (!session.ready) await session.restore()
  if (to.meta.public) return session.signedIn && to.name === 'login' ? { name: 'dashboard' } : true
  if (!session.signedIn) return { name: 'login', query: to.fullPath === '/' ? {} : { next: to.fullPath } }
  // Admin is for admins and, read-only, for supervisors who can see the audit log.
  if (to.meta.permission && !session.can(to.meta.permission) && !session.can(P.manageUsers)) return { name: 'dashboard' }
  return true
})

router.afterEach((to) => {
  document.title = to.meta.title ? `${to.meta.title} · Outback Ops` : 'Outback Ops'
})

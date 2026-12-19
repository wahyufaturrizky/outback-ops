import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'
import { computed, toValue, type MaybeRefOrGetter } from 'vue'
import { http } from './client'
import type * as T from './types'

const get = async <R>(url: string, params?: object) => (await http.get<R>(url, { params })).data

// Query keys in one place, so a mutation can refresh exactly what it changed.
export const keys = {
  dashboard: ['dashboard'] as const,
  fields: ['fields'] as const,
  wells: ['wells'] as const,
  well: (id: string) => ['wells', id] as const,
  dynacard: (id: string) => ['wells', id, 'dynacard'] as const,
  alarms: ['alarms'] as const,
  workOrders: ['work-orders'] as const,
  workOrder: (id: string) => ['work-orders', id] as const,
  permits: ['permits'] as const,
  permit: (id: string) => ['permits', id] as const,
  hse: ['hse'] as const,
  incident: (id: string) => ['hse', 'incidents', id] as const,
  emissions: ['emissions'] as const,
  users: ['admin', 'users'] as const,
  roles: ['admin', 'roles'] as const,
  audit: ['admin', 'audit'] as const,
  assistantRuns: (days: number) => ['admin', 'assistant-runs', days] as const,
}

export const useAuthConfig = () =>
  useQuery({ queryKey: ['auth-config'], queryFn: () => get<T.AuthConfig>('/auth/config'), staleTime: Infinity, retry: 4 })

export const useDashboard = () =>
  useQuery({ queryKey: keys.dashboard, queryFn: () => get<T.Dashboard>('/dashboard'), refetchInterval: 60_000 })

export const useFields = () => useQuery({ queryKey: keys.fields, queryFn: () => get<T.Field[]>('/fields'), staleTime: 10 * 60_000 })

export const useWells = () => useQuery({ queryKey: keys.wells, queryFn: () => get<T.WellRow[]>('/wells') })

export const useWell = (id: MaybeRefOrGetter<string>) =>
  useQuery({ queryKey: computed(() => keys.well(toValue(id))), queryFn: () => get<T.WellDetail>(`/wells/${toValue(id)}`) })

export const useDynaCard = (id: MaybeRefOrGetter<string>, enabled: MaybeRefOrGetter<boolean>) =>
  useQuery({
    queryKey: computed(() => keys.dynacard(toValue(id))),
    queryFn: () => get<T.DynaCard>(`/wells/${toValue(id)}/dynacard`),
    enabled: computed(() => toValue(enabled)),
  })

export const useWorkOrders = () => useQuery({ queryKey: keys.workOrders, queryFn: () => get<T.WorkOrderRow[]>('/work-orders') })
export const useWorkOrder = (id: MaybeRefOrGetter<string | null>) =>
  useQuery({
    queryKey: computed(() => keys.workOrder(toValue(id) ?? '')),
    queryFn: () => get<T.WorkOrderDetail>(`/work-orders/${toValue(id)}`),
    enabled: computed(() => !!toValue(id)),
  })

export const usePermits = () => useQuery({ queryKey: keys.permits, queryFn: () => get<T.PermitRow[]>('/permits') })
export const usePermit = (id: MaybeRefOrGetter<string | null>) =>
  useQuery({
    queryKey: computed(() => keys.permit(toValue(id) ?? '')),
    queryFn: () => get<T.PermitDetail>(`/permits/${toValue(id)}`),
    enabled: computed(() => !!toValue(id)),
  })

export const useHseSummary = () => useQuery({ queryKey: [...keys.hse, 'summary'], queryFn: () => get<T.HseSummary>('/hse/summary') })
export const useIncidents = () => useQuery({ queryKey: [...keys.hse, 'incidents'], queryFn: () => get<T.IncidentRow[]>('/hse/incidents') })
export const useIncident = (id: MaybeRefOrGetter<string | null>) =>
  useQuery({
    queryKey: computed(() => keys.incident(toValue(id) ?? '')),
    queryFn: () => get<T.IncidentDetail>(`/hse/incidents/${toValue(id)}`),
    enabled: computed(() => !!toValue(id)),
  })

export const useEmissions = () => useQuery({ queryKey: keys.emissions, queryFn: () => get<T.Emissions>('/emissions') })

export const useUsers = () => useQuery({ queryKey: keys.users, queryFn: () => get<T.UserRow[]>('/admin/users') })
export const useRoles = () => useQuery({ queryKey: keys.roles, queryFn: () => get<T.RoleOption[]>('/admin/roles'), staleTime: Infinity })
export const useAudit = () => useQuery({ queryKey: keys.audit, queryFn: () => get<T.AuditRow[]>('/admin/audit') })
export const useAssistantUsage = (days: MaybeRefOrGetter<number>, enabled: MaybeRefOrGetter<boolean>) =>
  useQuery({
    queryKey: computed(() => keys.assistantRuns(toValue(days))),
    queryFn: () => get<T.AssistantUsage>('/admin/assistant-runs', { days: toValue(days) }),
    enabled: computed(() => toValue(enabled)),
  })

/**
 * Runs a POST and refreshes the queries it affects. Each workflow page uses this for create and for every action button.
 */
export function usePost<TBody, TResult>(url: (body: TBody) => string, invalidate: readonly (readonly unknown[])[]) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async (body: TBody) => (await http.post<TResult>(url(body), body)).data,
    onSuccess: () => {
      for (const key of [...invalidate, keys.dashboard, keys.audit]) client.invalidateQueries({ queryKey: key })
    },
  })
}

export function useAcknowledgeAlarm() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => (await http.post<T.Alarm>(`/alarms/${id}/acknowledge`)).data,
    onSuccess: () => {
      client.invalidateQueries({ queryKey: keys.dashboard })
      client.invalidateQueries({ queryKey: keys.wells })
    },
  })
}

export function useSetRole() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, role }: { id: string; role: T.Role }) => (await http.put<T.UserRow>(`/admin/users/${id}/role`, { role })).data,
    onSuccess: () => {
      client.invalidateQueries({ queryKey: keys.users })
      client.invalidateQueries({ queryKey: keys.audit })
    },
  })
}

/** Fetched only while the assistant is open: it checks whether a model is reachable. */
export const useAssistantStatus = (enabled: MaybeRefOrGetter<boolean>) =>
  useQuery({
    queryKey: ['assistant'],
    queryFn: () => get<T.AssistantStatus>('/assistant'),
    enabled: computed(() => toValue(enabled)),
    staleTime: 60_000,
  })

/** A small local model can take a while, so this call waits longer than the rest. */
export const askAssistant = (question: string, earlier: { question: string; answer: string }[]) =>
  http.post<T.AssistantAnswer>('/assistant', { question, earlier }, { timeout: 120_000 }).then((r) => r.data)

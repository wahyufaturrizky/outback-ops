<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { mdiPlus, mdiClose } from '@mdi/js'
import { keys, usePost, useWorkOrder, useWorkOrders } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { ActionInput, WorkOrderDetail, WorkOrderRow, WorkOrderStatus } from '@/api/types'
import { useSession, P } from '@/stores/session'
import { PageHeader, StatusChip } from '@/components/ui'
import WorkflowPanel from '@/components/WorkflowPanel.vue'
import WorkOrderForm from '@/components/WorkOrderForm.vue'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { date, dateTime, label } from '@/lib/format'

const route = useRoute()
const router = useRouter()
const session = useSession()
const list = useWorkOrders()
const creating = ref(false)
const tab = ref<'open' | 'mine' | 'done' | 'all'>('open')

/** The open work order lives in the URL, so a link from a well or a colleague opens it directly. */
const selected = computed(() => (typeof route.query.id === 'string' ? route.query.id : null))
const detail = useWorkOrder(selected)
const select = (id: string | null) => router.replace({ query: id ? { id } : {} })

const stages: WorkOrderStatus[] = ['Raised', 'Reviewed', 'Approved', 'InProgress', 'Completed']
const counts = computed(() => Object.fromEntries(stages.map((s) => [s, (list.data.value ?? []).filter((w) => w.status === s).length])))

const rows = computed(() => {
  const all = list.data.value ?? []
  switch (tab.value) {
    case 'open': return all.filter((w) => !['Completed', 'Rejected'].includes(w.status))
    case 'mine': return all.filter((w) => w.raisedBy === session.user?.name)
    case 'done': return all.filter((w) => ['Completed', 'Rejected'].includes(w.status))
    default: return all
  }
})

const headers = [
  { title: 'Ref', key: 'reference' },
  { title: 'Title', key: 'title' },
  { title: 'Well', key: 'wellCode' },
  { title: 'Priority', key: 'priority' },
  { title: 'Type', key: 'type' },
  { title: 'Status', key: 'status' },
  { title: 'Raised by', key: 'raisedBy' },
  { title: 'Updated', key: 'updatedAt' },
]

const act = usePost<ActionInput & { action: string }, WorkOrderDetail>((b) => `/work-orders/${selected.value}/${b.action}`, [keys.workOrders, keys.wells])
const run = (action: string, input: ActionInput) => act.mutate({ action, ...input }, { onSuccess: () => detail.refetch() })

const loadScene = () => import('@/scenes/orders')
const scene = computed(() => ({ counts: counts.value, selected: detail.data.value?.workOrder.status }))
const signs = computed<Sign[]>(() => stages.map((s) => ({ id: s, text: `${label(s)} · ${counts.value[s]}` })))
</script>

<template>
  <div class="page">
    <PageHeader title="Work orders" subtitle="Raised in the field, reviewed by engineering, approved by the supervisor, done by the crew.">
      <v-btn v-if="session.can(P.raiseWorkOrder)" color="secondary" :prepend-icon="mdiPlus" @click="creating = true">Raise work order</v-btn>
    </PageHeader>

    <ScenePanel v-if="list.data.value" class="mb-4" title="From the field to finished" :load="loadScene" :state="scene" :signs="signs" :height="300"
                note="One crate is one work order, up to 18 for each step. The ute stands where most open work waits, or where the work order you open is. Drag to turn." />

    <div class="pipeline mb-4">
      <div v-for="(s, i) in stages" :key="s" class="stage">
        <span class="n display">{{ counts[s] }}</span>
        <span class="muted text-body-medium">{{ label(s) }}</span>
        <span v-if="i < stages.length - 1" class="arrow" />
      </div>
    </div>

    <v-alert v-if="list.error.value" type="error" variant="tonal">{{ messageOf(list.error.value) }}</v-alert>
    <v-card>
      <v-tabs v-model="tab" color="secondary" class="px-2">
        <v-tab value="open">Open</v-tab>
        <v-tab value="mine">Raised by me</v-tab>
        <v-tab value="done">Closed</v-tab>
        <v-tab value="all">All</v-tab>
      </v-tabs>
      <v-data-table :headers="headers" :items="rows" :loading="list.isPending.value" class="clickable" items-per-page="25"
                    :row-props="({ item }: { item: WorkOrderRow }) => ({ class: item.id === selected ? 'bg-surface-variant' : '' })"
                    @click:row="(_: unknown, { item }: { item: WorkOrderRow }) => select(item.id)">
        <template #[`item.reference`]="{ item }"><strong>{{ item.reference }}</strong></template>
        <template #[`item.priority`]="{ item }"><StatusChip :value="item.priority" /></template>
        <template #[`item.status`]="{ item }"><StatusChip :value="item.status" /></template>
        <template #[`item.updatedAt`]="{ item }">{{ dateTime(item.updatedAt) }}</template>
      </v-data-table>
    </v-card>

    <v-navigation-drawer :model-value="!!selected" location="right" temporary disable-route-watcher width="520" @update:model-value="(v: boolean) => !v && select(null)">
      <div v-if="detail.data.value" class="pa-5">
        <div class="d-flex align-start justify-space-between ga-2">
          <div>
            <div class="muted text-body-medium">{{ detail.data.value.workOrder.reference }} · {{ detail.data.value.workOrder.wellCode }}</div>
            <h2 class="display text-headline-small mt-1">{{ detail.data.value.workOrder.title }}</h2>
          </div>
          <v-btn icon variant="text" size="small" aria-label="Close" @click="select(null)"><v-icon :icon="mdiClose" /></v-btn>
        </div>
        <div class="d-flex flex-wrap ga-2 my-3">
          <StatusChip :value="detail.data.value.workOrder.status" />
          <StatusChip :value="detail.data.value.workOrder.priority" />
          <v-chip size="small" variant="outlined" label>{{ detail.data.value.workOrder.type }}</v-chip>
        </div>
        <p class="mb-3">{{ detail.data.value.description }}</p>
        <div class="facts mb-5">
          <div><span class="muted">Raised by</span>{{ detail.data.value.workOrder.raisedBy }}</div>
          <div><span class="muted">Due</span>{{ date(detail.data.value.workOrder.dueDate) }}</div>
          <div><span class="muted">Estimate</span>{{ detail.data.value.estimatedHours ?? '–' }} h</div>
          <div><span class="muted">Well</span><router-link :to="`/wells/${detail.data.value.workOrder.wellId}`">{{ detail.data.value.workOrder.wellCode }}</router-link></div>
        </div>
        <WorkflowPanel :actions="detail.data.value.actions" :history="detail.data.value.history" :busy="act.isPending.value"
                       :error="act.error.value ? messageOf(act.error.value) : ''"
                       read-only-hint="Nothing for your role to do on this work order right now." @run="run" />
      </div>
      <v-skeleton-loader v-else type="article" class="pa-4" />
    </v-navigation-drawer>

    <WorkOrderForm v-model="creating" @created="(id) => { creating = false; select(id) }" />
  </div>
</template>

<style scoped>
.pipeline {
  display: grid;
  grid-template-columns: repeat(5, 1fr);
  gap: 10px;
}
.stage {
  position: relative;
  display: flex;
  align-items: baseline;
  gap: 10px;
  padding: 14px 18px;
  border-radius: 12px;
  background: rgb(var(--v-theme-surface));
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
}
.n {
  font-size: 2rem;
}
.arrow {
  position: absolute;
  right: -9px;
  top: 50%;
  width: 8px;
  height: 8px;
  border-top: 2px solid rgb(var(--v-theme-secondary));
  border-right: 2px solid rgb(var(--v-theme-secondary));
  transform: translateY(-50%) rotate(45deg);
  z-index: 1;
}
@media (max-width: 700px) {
  .pipeline {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
  .arrow {
    display: none;
  }
}
</style>

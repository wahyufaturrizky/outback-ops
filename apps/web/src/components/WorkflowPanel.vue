<script setup lang="ts">
/**
 * The buttons a person may press on a work order, permit or incident, and the history so far.
 * The server decides which actions are allowed; this only draws them and collects what each one needs.
 */
import { computed, ref } from 'vue'
import { mdiAccountCircleOutline } from '@mdi/js'
import type { ActionInput, ActionView, HistoryItem } from '@/api/types'
import { dateTime } from '@/lib/format'

type Extra = 'gasTest' | 'rootCause'

const props = defineProps<{
  actions: ActionView[]
  history: HistoryItem[]
  busy?: boolean
  error?: string
  /** Extra inputs for an action, such as the gas test for an HSE check. */
  extras?: Record<string, Extra[]>
  /** Shown when the person may not act, so they know why there are no buttons. */
  readOnlyHint?: string
}>()
const emit = defineEmits<{ run: [action: string, input: ActionInput] }>()

const open = ref<ActionView | null>(null)
const note = ref('')
const gas = ref<string>('')
const rootCause = ref('')
const actionsTaken = ref('')
const needs = computed(() => (open.value ? (props.extras?.[open.value.action] ?? []) : []))

function press(a: ActionView) {
  if (a.noteRequired || props.extras?.[a.action]?.length) {
    note.value = gas.value = rootCause.value = actionsTaken.value = ''
    open.value = a
  } else {
    emit('run', a.action, {})
  }
}

function confirm() {
  if (!open.value) return
  emit('run', open.value.action, {
    note: note.value || undefined,
    gasTestLelPercent: gas.value === '' ? undefined : Number(gas.value),
    rootCause: rootCause.value || undefined,
    actions: actionsTaken.value || undefined,
  })
  open.value = null
}

const canConfirm = computed(() => {
  if (open.value?.noteRequired && !note.value.trim()) return false
  if (needs.value.includes('gasTest') && gas.value === '') return false
  if (needs.value.includes('rootCause') && (!rootCause.value.trim() || !actionsTaken.value.trim())) return false
  return true
})
</script>

<template>
  <div>
    <v-alert v-if="error" type="error" variant="tonal" density="compact" class="mb-3">{{ error }}</v-alert>
    <div v-if="actions.length" class="d-flex flex-wrap ga-2 mb-4">
      <v-btn v-for="a in actions" :key="a.action" :color="a.tone" :variant="a.tone === 'error' ? 'outlined' : 'flat'" :loading="busy" @click="press(a)">
        {{ a.label }}
      </v-btn>
    </div>
    <p v-else-if="readOnlyHint" class="text-body-medium muted mb-4">{{ readOnlyHint }}</p>

    <h3 class="text-title-medium font-weight-bold mb-2">History</h3>
    <v-timeline side="end" density="compact" align="start" truncate-line="both">
      <v-timeline-item v-for="(h, i) in history" :key="i" size="x-small" :dot-color="i === history.length - 1 ? 'secondary' : 'primary'">
        <div class="text-body-medium">
          <strong class="text-capitalize">{{ h.action }}</strong> · {{ h.actorName }}
          <div class="muted text-body-small">{{ dateTime(h.at) }}</div>
          <div v-if="h.note" class="note">{{ h.note }}</div>
        </div>
      </v-timeline-item>
    </v-timeline>

    <v-dialog :model-value="!!open" max-width="480" @update:model-value="open = null">
      <v-card v-if="open">
        <v-card-title class="pt-5 px-6">{{ open.label }}</v-card-title>
        <v-card-text class="px-6">
          <v-text-field v-if="needs.includes('gasTest')" v-model="gas" label="Gas test reading" suffix="% LEL" type="number" min="0" max="100"
                        hint="Work can go ahead below 10% of the lower explosive limit." persistent-hint class="mb-3" />
          <template v-if="needs.includes('rootCause')">
            <v-textarea v-model="rootCause" label="Root cause" />
            <v-textarea v-model="actionsTaken" label="Actions taken so it does not happen again" />
          </template>
          <v-textarea v-model="note" :label="open.noteRequired ? 'Note (required)' : 'Note (optional)'" :prepend-inner-icon="mdiAccountCircleOutline" />
        </v-card-text>
        <v-card-actions class="px-6 pb-5">
          <v-spacer />
          <v-btn variant="text" @click="open = null">Cancel</v-btn>
          <v-btn :color="open.tone" variant="flat" :disabled="!canConfirm" @click="confirm">{{ open.label }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<style scoped>
.note {
  margin-top: 4px;
  padding: 6px 10px;
  border-radius: 8px;
  background: rgba(var(--v-theme-on-surface), 0.05);
}
</style>

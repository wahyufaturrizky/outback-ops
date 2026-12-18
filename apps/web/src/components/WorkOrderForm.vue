<script setup lang="ts">
import { computed, watch } from 'vue'
import { useForm } from 'vee-validate'
import { z } from 'zod'
import { keys, usePost, useWells } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { Priority, WorkOrderDetail, WorkOrderType } from '@/api/types'
import { zodSchema } from '@/lib/forms'

const open = defineModel<boolean>({ required: true })
const props = defineProps<{ wellId?: string; preset?: { title: string; description: string; priority: Priority; type: WorkOrderType } }>()
const emit = defineEmits<{ created: [id: string] }>()

const wells = useWells()
const post = usePost<object, WorkOrderDetail>(() => '/work-orders', [keys.workOrders, keys.wells])

const schema = z.object({
  wellId: z.string({ error: 'Choose a well.' }).min(1, 'Choose a well.'),
  title: z.string().trim().min(4, 'Give it a short title.').max(140, 'Keep the title under 140 characters.'),
  description: z.string().trim().min(10, 'Describe the work in a sentence or two.'),
  priority: z.enum(['Low', 'Medium', 'High', 'Critical']),
  type: z.enum(['Corrective', 'Preventive', 'Predictive']),
  dueDate: z.string().optional(),
  estimatedHours: z.coerce.number().min(0.5, 'At least half an hour.').max(500).optional().or(z.literal('')),
})
const { defineField, handleSubmit, errors, resetForm } = useForm({ validationSchema: zodSchema(schema) })
const [wellId, wellAttrs] = defineField('wellId')
const [title, titleAttrs] = defineField('title')
const [description, descriptionAttrs] = defineField('description')
const [priority] = defineField('priority')
const [type] = defineField('type')
const [dueDate] = defineField('dueDate')
const [estimatedHours] = defineField('estimatedHours')

watch(open, (isOpen) => {
  if (!isOpen) return
  post.reset()
  resetForm({
    values: {
      wellId: props.wellId ?? '',
      title: props.preset?.title ?? '',
      description: props.preset?.description ?? '',
      priority: props.preset?.priority ?? 'Medium',
      type: props.preset?.type ?? 'Corrective',
      dueDate: '',
      estimatedHours: '',
    },
  })
})

const wellItems = computed(() => (wells.data.value ?? []).map((w) => ({ title: `${w.code} · ${w.name} (${w.fieldName})`, value: w.id })))

const submit = handleSubmit(async (v) => {
  const result = await post.mutateAsync({ ...v, dueDate: v.dueDate || null, estimatedHours: v.estimatedHours === '' ? null : v.estimatedHours })
  emit('created', result.workOrder.id)
})
</script>

<template>
  <v-dialog v-model="open" max-width="640">
    <v-card>
      <v-card-title class="pt-5 px-6">Raise a work order</v-card-title>
      <form novalidate @submit.prevent="submit">
        <v-card-text class="px-6">
          <v-alert v-if="post.error.value" type="error" variant="tonal" density="compact" class="mb-4">{{ messageOf(post.error.value) }}</v-alert>
          <v-autocomplete v-model="wellId" v-bind="wellAttrs" :items="wellItems" label="Well" :disabled="!!props.wellId" :error-messages="errors.wellId" />
          <v-text-field v-model="title" v-bind="titleAttrs" label="Title" counter="140" :error-messages="errors.title" />
          <v-textarea v-model="description" v-bind="descriptionAttrs" label="What needs doing, and why" :error-messages="errors.description" />
          <v-row dense>
            <v-col cols="6"><v-select v-model="priority" :items="['Low', 'Medium', 'High', 'Critical']" label="Priority" /></v-col>
            <v-col cols="6"><v-select v-model="type" :items="['Corrective', 'Preventive', 'Predictive']" label="Type" /></v-col>
            <v-col cols="6"><v-text-field v-model="dueDate" type="date" label="Due" /></v-col>
            <v-col cols="6"><v-text-field v-model="estimatedHours" type="number" label="Estimate" suffix="hours" :error-messages="errors.estimatedHours" /></v-col>
          </v-row>
          <p class="text-body-small muted">An engineer reviews it, then a supervisor approves it. You cannot approve your own.</p>
        </v-card-text>
        <v-card-actions class="px-6 pb-5">
          <v-spacer />
          <v-btn variant="text" @click="open = false">Cancel</v-btn>
          <v-btn type="submit" color="secondary" variant="flat" :loading="post.isPending.value">Raise</v-btn>
        </v-card-actions>
      </form>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { mdiCreation, mdiClose, mdiSend, mdiDatabaseSearchOutline } from '@mdi/js'
import { askAssistant, useAssistantStatus } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { AssistantAnswer } from '@/api/types'
import { assistantContext } from '@/lib/assistant'

interface Turn {
  question: string
  answer?: AssistantAnswer
  error?: string
}

/**
 * Answers from the guides and from data the person may already see, and shows where every answer came from.
 * Two suggestion chips, a Send button and a Close button: nothing else to learn.
 */
const isOpen = ref(false)
const turns = ref<Turn[]>([])
const text = ref('')
const talk = ref<HTMLElement>()
const box = ref<HTMLInputElement>()
const opener = ref<HTMLButtonElement>()
const status = useAssistantStatus(isOpen)

const busy = computed(() => turns.value.some((t) => !t.answer && !t.error))
const about = computed(() => {
  if (!status.data.value) return 'Guides and live data'
  const model = status.data.value.model
  return model ? `AI answers by ${model}` : 'Searches guides and data, no AI model connected'
})
const chips = computed(() => {
  const asked = turns.value.map((t) => t.question)
  const well = assistantContext.value
  return [...(well ? [`Sum up well ${well}`] : []), ...(status.data.value?.suggestions ?? [])]
    .filter((chip) => !asked.includes(chip))
    .slice(0, 2)
})

function open() {
  isOpen.value = true
  nextTick(() => box.value?.focus())
}

function close() {
  if (!isOpen.value) return
  isOpen.value = false
  nextTick(() => opener.value?.focus())
}

async function ask(input: string) {
  const question = input.trim()
  if (!question || busy.value) return
  text.value = ''
  const earlier = turns.value.filter((t) => t.answer).slice(-3).map((t) => ({ question: t.question, answer: t.answer!.text }))
  turns.value.push({ question })
  scroll()
  const turn = turns.value[turns.value.length - 1]!
  try {
    turn.answer = await askAssistant(question, earlier)
  } catch (e) {
    turn.error = messageOf(e)
  }
  scroll()
}

function scroll() {
  nextTick(() => talk.value?.scrollTo({ top: 1e6, behavior: 'smooth' }))
}
</script>

<template>
  <div class="assistant" @keydown.escape="close">
    <section v-if="isOpen" role="dialog" aria-labelledby="assistant-title">
      <header>
        <span class="mark"><v-icon :icon="mdiCreation" size="18" /></span>
        <div class="grow">
          <h2 id="assistant-title">Ask Outback</h2>
          <p>{{ about }}</p>
        </div>
        <button type="button" class="plain" aria-label="Close assistant" @click="close"><v-icon :icon="mdiClose" /></button>
      </header>

      <div ref="talk" class="talk" aria-live="polite">
        <p v-if="!turns.length" class="hello">
          Ask how things work, or about the wells, work and figures you can see. I can look things up but never change anything.
        </p>
        <template v-for="(turn, i) in turns" :key="i">
          <p class="question">{{ turn.question }}</p>
          <div v-if="turn.answer" class="answer">
            <p class="words">{{ turn.answer.text }}</p>
            <p v-if="turn.answer.lookedUp.length" class="from">
              <v-icon :icon="mdiDatabaseSearchOutline" size="14" />Looked up: {{ turn.answer.lookedUp.join(', ') }}
            </p>
            <details v-if="turn.answer.sources.length">
              <summary>{{ turn.answer.outcome === 'Model' ? 'Guide sections it was given' : 'From the guide' }} ({{ turn.answer.sources.length }})</summary>
              <blockquote v-for="s in turn.answer.sources" :key="s.section"><strong>{{ s.guide }}: {{ s.section }}</strong>{{ s.text }}</blockquote>
            </details>
          </div>
          <p v-else-if="turn.error" class="answer error">{{ turn.error }}</p>
          <p v-else class="answer wait" aria-label="Looking that up"><i /><i /><i /></p>
        </template>
      </div>

      <div v-if="!busy && chips.length" class="chips">
        <button v-for="chip in chips" :key="chip" type="button" @click="ask(chip)">{{ chip }}</button>
      </div>
      <form @submit.prevent="ask(text)">
        <input ref="box" v-model="text" maxlength="500" placeholder="Type a question" aria-label="Your question" autocomplete="off" />
        <button class="send" :disabled="busy || !text.trim()" aria-label="Send"><v-icon :icon="mdiSend" size="20" /></button>
      </form>
    </section>

    <button ref="opener" type="button" class="open" :class="{ away: isOpen }" aria-haspopup="dialog" :aria-expanded="isOpen" @click="open">
      <v-icon :icon="mdiCreation" /><span>Ask Outback</span>
    </button>
  </div>
</template>

<style scoped>
.assistant {
  position: fixed;
  right: 24px;
  bottom: 24px;
  z-index: 1010;
  font-family: Barlow, sans-serif;
}
.open {
  display: flex;
  align-items: center;
  gap: 10px;
  height: 54px;
  padding: 0 22px 0 18px;
  border: 0;
  border-radius: 99px;
  background: #0e3b4f;
  color: #fff;
  font: 600 1rem Barlow, sans-serif;
  box-shadow: 0 8px 24px #07273050;
  cursor: pointer;
  transition: transform 0.3s cubic-bezier(0.2, 0.9, 0.3, 1.2), background 0.2s;
}
.open .v-icon,
.mark {
  color: #f6a04d;
}
.open:hover {
  background: #145470;
  transform: perspective(500px) rotateX(14deg) rotateY(-8deg) translateY(-3px);
}
.open.away {
  visibility: hidden;
}
section {
  position: absolute;
  right: 0;
  bottom: 0;
  display: flex;
  flex-direction: column;
  width: 400px;
  height: min(620px, calc(100dvh - 110px));
  border-radius: 20px;
  background: rgb(var(--v-theme-surface));
  color: rgb(var(--v-theme-on-surface));
  box-shadow: 0 20px 60px #07273060;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  overflow: hidden;
  transform-origin: bottom right;
  animation: unfold 0.42s cubic-bezier(0.2, 0.9, 0.3, 1);
}
@keyframes unfold {
  from {
    opacity: 0;
    transform: perspective(1100px) rotateX(-38deg) rotateY(26deg) scale(0.7);
  }
}
header {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 16px 14px 16px 18px;
  background: #0e3b4f;
  color: #fff;
}
.grow {
  flex: 1;
}
header h2 {
  font: 600 1.15rem 'Barlow Condensed', sans-serif;
  letter-spacing: 0.02em;
}
header p {
  color: #b9d0d5;
  font-size: 0.82rem;
}
.mark {
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 50%;
  background: #ffffff14;
}
.plain {
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  border: 0;
  border-radius: 50%;
  background: none;
  color: #fff;
  cursor: pointer;
}
.plain:hover {
  background: #ffffff1f;
}
.talk {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 18px;
  overflow-y: auto;
  overscroll-behavior: contain;
}
.hello {
  opacity: 0.7;
}
.question {
  align-self: end;
  max-width: 85%;
  padding: 10px 14px;
  border-radius: 16px 16px 4px;
  background: #145470;
  color: #fff;
  overflow-wrap: anywhere;
}
.answer {
  align-self: start;
  display: grid;
  gap: 10px;
  max-width: 92%;
  padding: 12px 14px;
  border-radius: 16px 16px 16px 4px;
  background: rgba(var(--v-theme-on-surface), 0.06);
  overflow-wrap: anywhere;
  transform-origin: left top;
  animation: arrive 0.4s cubic-bezier(0.2, 0.9, 0.3, 1);
}
@keyframes arrive {
  from {
    opacity: 0;
    transform: perspective(700px) rotateX(-55deg) translateY(10px);
  }
}
.words {
  white-space: pre-line;
}
.error {
  color: rgb(var(--v-theme-error));
}
.from {
  display: flex;
  align-items: center;
  gap: 6px;
  opacity: 0.7;
  font-size: 0.82rem;
}
details {
  font-size: 0.85rem;
}
summary {
  color: rgb(var(--v-theme-secondary));
  font-weight: 600;
  cursor: pointer;
}
blockquote {
  margin: 10px 0 0;
  padding-left: 12px;
  border-left: 3px solid #f26b1d;
  opacity: 0.85;
}
blockquote strong {
  display: block;
}
.wait {
  display: flex;
  gap: 5px;
  padding: 16px;
}
.wait i {
  width: 10px;
  height: 10px;
  border-radius: 50%;
  background: radial-gradient(circle at 32% 28%, #ffd9b8, #f26b1d 48%, #a8410a);
  animation: bounce 1.2s ease-in-out infinite;
}
.wait i:nth-child(2) {
  animation-delay: 0.2s;
}
.wait i:nth-child(3) {
  animation-delay: 0.4s;
}
/* Three balls that roll away from the reader and back. */
@keyframes bounce {
  0%,
  100% {
    transform: perspective(90px) translateZ(0);
  }
  50% {
    transform: perspective(90px) translate3d(0, -7px, -70px);
    opacity: 0.6;
  }
}
.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  padding: 0 18px 12px;
}
.chips button {
  padding: 8px 13px;
  border: 1px solid rgba(var(--v-theme-secondary), 0.5);
  border-radius: 99px;
  background: transparent;
  color: rgb(var(--v-theme-secondary));
  font: 600 0.87rem Barlow, sans-serif;
  text-align: left;
  cursor: pointer;
}
.chips button:hover {
  background: rgba(var(--v-theme-secondary), 0.1);
}
form {
  display: flex;
  gap: 8px;
  padding: 12px;
  border-top: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
}
form input {
  flex: 1;
  min-width: 0;
  height: 44px;
  padding: 0 16px;
  border: 1px solid rgba(var(--v-theme-on-surface), 0.3);
  border-radius: 99px;
  background: transparent;
  color: inherit;
  font: inherit;
  outline: none;
}
form input:focus {
  border-color: rgb(var(--v-theme-secondary));
}
.send {
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  border: 0;
  border-radius: 50%;
  background: #f26b1d;
  color: #fff;
  cursor: pointer;
}
.send:disabled {
  opacity: 0.45;
  cursor: default;
}
@media (max-width: 640px) {
  .assistant {
    right: 16px;
    bottom: 16px;
  }
  .open {
    width: 56px;
    height: 56px;
    padding: 0;
    justify-content: center;
  }
  .open span {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
  }
  section {
    position: fixed;
    inset: 0;
    width: auto;
    height: auto;
    border-radius: 0;
  }
}
</style>

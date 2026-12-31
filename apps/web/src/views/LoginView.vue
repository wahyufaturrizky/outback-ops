<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useForm } from 'vee-validate'
import { z } from 'zod'
import { mdiArrowRight, mdiMicrosoft, mdiEyeOutline, mdiEyeOffOutline, mdiLanConnect, mdiCheckCircle } from '@mdi/js'
import LoginScene from '@/scenes/LoginScene.vue'
import SiteFooter from '@/components/SiteFooter.vue'
import { http, messageOf } from '@/api/client'
import { useAuthConfig } from '@/api/queries'
import { useSession } from '@/stores/session'
import { zodSchema } from '@/lib/forms'
import { signInWithMicrosoft } from '@/lib/microsoft'

const session = useSession()
const router = useRouter()
const route = useRoute()
const config = useAuthConfig()

const tab = ref<'signin' | 'register'>('signin')
const busy = ref(false)
const eager = ref(false)
const error = ref(route.query.expired ? 'Your session ended. Sign in again.' : '')
const showPassword = ref(false)
const server = ref<'waking' | 'ready'>('waking')

/** Faster pumpjack while the person types, faster still while signing in. */
const pace = computed(() => (busy.value ? 4 : eager.value ? 1.8 : 1))

/** Matches the accounts in the API's demo data (Data/Seed.cs). Remove together with that data. */
const people = [
  { name: 'Jack Murray', does: 'Field operator: raises work, runs permits on site', email: 'jack.murray@demo.outback.test' },
  { name: 'Priya Sharma', does: 'Production engineer: reads the pump cards, reviews work', email: 'priya.sharma@demo.outback.test' },
  { name: 'Kirra Thompson', does: 'HSE officer: gas tests, permits and incidents', email: 'kirra.thompson@demo.outback.test' },
  { name: "Sarah O'Connell", does: 'Operations supervisor: approves work and permits', email: 'sarah.oconnell@demo.outback.test' },
  { name: 'Tom Nguyen', does: 'Admin: people, roles and the audit log', email: 'tom.nguyen@demo.outback.test' },
]

const signInForm = useForm({
  validationSchema: zodSchema(z.object({
    email: z.string().trim().min(1, 'Enter your email.').email('Enter a valid email.'),
    password: z.string().min(1, 'Enter your password.'),
  })),
  initialValues: { email: '', password: '' },
})
const [email, emailAttrs] = signInForm.defineField('email')
const [password, passwordAttrs] = signInForm.defineField('password')

const registerForm = useForm({
  validationSchema: zodSchema(z.object({
    name: z.string().trim().min(2, 'Enter your full name.'),
    email: z.string().trim().email('Enter a valid email.'),
    password: z.string().min(8, 'Use at least 8 characters.'),
  })),
  initialValues: { name: '', email: '', password: '' },
})
const [regName, regNameAttrs] = registerForm.defineField('name')
const [regEmail, regEmailAttrs] = registerForm.defineField('email')
const [regPassword, regPasswordAttrs] = registerForm.defineField('password')

async function run(action: () => Promise<void>) {
  busy.value = true
  error.value = ''
  try {
    await action()
    await router.replace(typeof route.query.next === 'string' ? route.query.next : '/')
  } catch (e) {
    error.value = messageOf(e)
  } finally {
    busy.value = false
  }
}

const signIn = signInForm.handleSubmit((v) => run(() => session.login(v.email, v.password)))
const register = registerForm.handleSubmit((v) => run(() => session.register(v.name, v.email, v.password)))
const signInAs = (address: string) => run(() => session.login(address, 'demo1234'))
const microsoft = () => run(async () => session.microsoft(await signInWithMicrosoft(config.data.value!)))

// The free API host sleeps. Wake it while the visitor is still looking at the scene.
onMounted(async () => {
  for (let i = 0; i < 20; i++) {
    try {
      await http.get('/health', { timeout: 15_000 })
      server.value = 'ready'
      return
    } catch {
      await new Promise((r) => setTimeout(r, 3000))
    }
  }
})
</script>

<template>
  <div class="login">
    <section class="stage">
      <LoginScene :pace="pace" />
      <div class="shade" />
      <header class="brand">
        <img src="/favicon.svg" alt="" width="38" height="38" />
        <span>Outback Ops</span>
      </header>
      <div class="pitch">
        <p class="eyebrow">Onshore operations · Cooper, Surat, Perth & Amadeus basins</p>
        <h1>Every well, every permit, every tonne, in one place.</h1>
        <p class="lede">Live pumpjack data, work that moves from field to approval, permits that check the gas first, and emissions against your Safeguard baseline.</p>
      </div>
    </section>

    <section class="entry">
      <div class="panel">
        <div class="d-flex align-center justify-space-between mb-2">
          <h2 class="display text-headline-large">{{ tab === 'signin' ? 'Sign in' : 'Create account' }}</h2>
          <v-chip size="small" variant="tonal" :color="server === 'ready' ? 'success' : 'warning'"
                  :prepend-icon="server === 'ready' ? mdiCheckCircle : mdiLanConnect">
            {{ server === 'ready' ? 'Server ready' : 'Waking the server…' }}
          </v-chip>
        </div>

        <v-tabs v-model="tab" color="secondary" density="compact" class="mb-5">
          <v-tab value="signin">Sign in</v-tab>
          <v-tab value="register">New account</v-tab>
        </v-tabs>

        <v-alert v-if="error" type="error" variant="tonal" density="compact" class="mb-4" role="alert">{{ error }}</v-alert>

        <v-window v-model="tab">
          <v-window-item value="signin">
            <form class="form" novalidate @submit.prevent="signIn" @focusin="eager = true" @focusout="eager = false">
              <v-text-field v-model="email" v-bind="emailAttrs" label="Email" type="email" autocomplete="username"
                            :error-messages="signInForm.errors.value.email" />
              <v-text-field v-model="password" v-bind="passwordAttrs" label="Password" autocomplete="current-password"
                            :type="showPassword ? 'text' : 'password'" :error-messages="signInForm.errors.value.password"
                            :append-inner-icon="showPassword ? mdiEyeOffOutline : mdiEyeOutline" @click:append-inner="showPassword = !showPassword" />
              <v-btn type="submit" color="secondary" size="large" block :loading="busy" class="mt-1">Sign in</v-btn>
            </form>
          </v-window-item>
          <v-window-item value="register">
            <form class="form" novalidate @submit.prevent="register" @focusin="eager = true" @focusout="eager = false">
              <v-text-field v-model="regName" v-bind="regNameAttrs" label="Full name" autocomplete="name" :error-messages="registerForm.errors.value.name" />
              <v-text-field v-model="regEmail" v-bind="regEmailAttrs" label="Work email" type="email" autocomplete="email" :error-messages="registerForm.errors.value.email" />
              <v-text-field v-model="regPassword" v-bind="regPasswordAttrs" label="Password" type="password" autocomplete="new-password"
                            :error-messages="registerForm.errors.value.password" hint="New accounts can view everything. An admin gives you a working role." persistent-hint />
              <v-btn type="submit" color="secondary" size="large" block :loading="busy" class="mt-3">Create account</v-btn>
            </form>
          </v-window-item>
        </v-window>

        <template v-if="config.data.value?.microsoftEnabled">
          <div class="or"><span>or</span></div>
          <v-btn variant="outlined" size="large" block :disabled="busy" :prepend-icon="mdiMicrosoft" @click="microsoft">Sign in with Microsoft</v-btn>
        </template>

        <div class="demo">
          <h3>Explore with a demo account</h3>
          <p class="muted text-body-medium mb-2">Each person sees the same data and can do different things with it.</p>
          <button v-for="p in people" :key="p.email" type="button" class="person" :disabled="busy"
                  @click="signInAs(p.email)" @pointerenter="eager = true" @pointerleave="eager = false">
            <span class="face">{{ p.name.split(' ').map((w) => w[0]).join('') }}</span>
            <span class="who"><strong>{{ p.name }}</strong><small>{{ p.does }}</small></span>
            <v-icon :icon="mdiArrowRight" class="go" />
          </button>
        </div>
      </div>
    </section>
    <SiteFooter class="credit" />
  </div>
</template>

<style scoped>
.login {
  display: grid;
  grid-template-columns: 1.25fr 1fr;
  grid-template-rows: 1fr auto;
  min-height: 100dvh;
  background: rgb(var(--v-theme-background));
}
.credit {
  grid-column: 1 / -1;
}
.stage {
  position: relative;
  overflow: hidden;
  display: flex;
  flex-direction: column;
  justify-content: flex-start;
  padding: 36px 48px;
  color: #fff;
  background: #14203a;
  min-height: 420px;
}
.shade {
  position: absolute;
  inset: 0;
  background: linear-gradient(180deg, #0b1424d9 0%, #0b142480 34%, #0b14244d 52%, #0b142400 66%);
  pointer-events: none;
}
.brand,
.pitch {
  position: relative;
  z-index: 1;
  pointer-events: none;
}
.brand {
  display: flex;
  align-items: center;
  gap: 12px;
  font: 700 1.7rem var(--display);
  letter-spacing: 0.02em;
}
.brand img {
  border-radius: 10px;
  box-shadow: 0 0 0 1px #ffffff40;
}
.pitch {
  margin-top: 8vh;
  max-width: 34rem;
}
.eyebrow {
  font: 600 0.8rem var(--body);
  text-transform: uppercase;
  letter-spacing: 0.14em;
  color: #f7c06b;
  margin-bottom: 12px;
}
.pitch h1 {
  font: 700 clamp(2.3rem, 1.4rem + 3vw, 4rem) / 0.98 var(--display);
  letter-spacing: -0.01em;
  text-shadow: 0 2px 30px #0b1424;
}
.lede {
  margin-top: 16px;
  font-size: 1.08rem;
  color: #e6dccd;
  text-shadow: 0 1px 14px #0b1424;
  max-width: 30rem;
}
.entry {
  display: grid;
  align-content: center;
  padding: 40px 28px;
}
.panel {
  width: min(100%, 470px);
  margin: 0 auto;
}
.form {
  display: grid;
  gap: 6px;
  padding-top: 4px;
}
.or {
  display: flex;
  align-items: center;
  gap: 12px;
  margin: 18px 0;
  color: rgba(var(--v-theme-on-surface), 0.5);
  font-size: 0.85rem;
}
.or::before,
.or::after {
  content: '';
  flex: 1;
  height: 1px;
  background: rgba(var(--v-theme-on-surface), 0.14);
}
.demo {
  display: grid;
  gap: 8px;
  margin-top: 28px;
  padding-top: 22px;
  border-top: 1px solid rgba(var(--v-theme-on-surface), 0.12);
}
.demo h3 {
  font: 600 1.2rem var(--display);
}
.person {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 10px 14px;
  border: 1px solid rgba(var(--v-theme-on-surface), 0.12);
  border-radius: 12px;
  background: rgb(var(--v-theme-surface));
  color: rgb(var(--v-theme-on-surface));
  text-align: left;
  cursor: pointer;
  transition: border-color 0.2s, transform 0.25s cubic-bezier(0.2, 0.9, 0.3, 1.2), box-shadow 0.25s;
}
.person:hover:not(:disabled) {
  border-color: rgb(var(--v-theme-secondary));
  /* The card swings towards the scene like a door. */
  transform: perspective(700px) rotateY(-7deg) rotateX(2deg) translateZ(14px);
  box-shadow: 12px 14px 24px -14px rgb(var(--v-theme-secondary));
}
.person:disabled {
  opacity: 0.6;
  cursor: progress;
}
.face {
  display: grid;
  place-items: center;
  flex: none;
  width: 38px;
  height: 38px;
  border-radius: 50%;
  background: #0e3b4f;
  color: #f7c06b;
  font: 700 0.95rem var(--display);
}
.who {
  flex: 1;
  display: grid;
  line-height: 1.3;
}
.who small {
  color: rgba(var(--v-theme-on-surface), 0.62);
}
.go {
  transition: transform 0.25s;
  color: rgb(var(--v-theme-secondary));
}
.person:hover .go {
  transform: translateX(4px);
}
.person:hover .face {
  animation: turn-coin 0.7s ease-out;
}
@media (max-width: 960px) {
  .login {
    grid-template-columns: 1fr;
    grid-template-rows: auto 1fr auto;
  }
  .stage {
    min-height: 380px;
    padding: 24px;
  }
  .pitch {
    margin-top: 28px;
  }
}
</style>

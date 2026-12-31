import { ref } from 'vue'

const KEY = 'scenesHidden'

/** One choice for every page: somebody who hides a scene wants the numbers. */
export const scenesHidden = ref(localStorage.getItem(KEY) === '1')

export function toggleScenes() {
  scenesHidden.value = !scenesHidden.value
  if (scenesHidden.value) localStorage.setItem(KEY, '1')
  else localStorage.removeItem(KEY)
}

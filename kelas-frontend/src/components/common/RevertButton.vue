<template>
  <div>
    <button class="btn btn-sm" :disabled="busy" @click="revert">{{ busy ? 'Verificando…' : 'Anular' }}</button>
    <p v-if="error" role="alert">{{ error }}</p>
  </div>
</template>

<script setup>
import { ref } from 'vue'

const props = defineProps({
  recordId: { type: String, required: true },
  service: { type: Object, required: true },
  confirmation: { type: String, required: true }
})

const emit = defineEmits(['reverted'])
const busy = ref(false)
const error = ref('')

async function revert() {
  busy.value = true
  error.value = ''
  try {
    const { data } = await props.service.canRevert(props.recordId)
    if (!data.canRevert) {
      error.value = data.reason
      return
    }
    if (!window.confirm(props.confirmation)) return

    await props.service.revert(props.recordId)
    emit('reverted')
  } catch (err) {
    error.value = err.response?.data?.error || 'No se pudo anular la operación.'
  } finally {
    busy.value = false
  }
}
</script>

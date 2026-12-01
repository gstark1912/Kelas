<template>
  <SearchableSelect
    :model-value="modelValue"
    :options="accounts.map(account => ({ value: account.id, label: account.name }))"
    :disabled="loading || error"
    :placeholder="loading ? 'Cargando cuentas…' : error ? 'Error al cargar cuentas' : 'Seleccionar cuenta'"
    label="Cuenta"
    @update:model-value="emit('update:modelValue', $event)"
  />
</template>

<script setup>
import SearchableSelect from '@/components/common/SearchableSelect.vue'
import { ref, onMounted } from 'vue'
import cashAccountService from '@/services/cashAccountService'

defineProps({
    modelValue: {
        type: String,
        default: ''
    }
})

const emit = defineEmits(['update:modelValue'])

const accounts = ref([])
const loading = ref(false)
const error = ref(false)

async function fetchAccounts() {
    loading.value = true
    error.value = false
    try {
        const response = await cashAccountService.getAll()
        accounts.value = response.data
    } catch {
        error.value = true
    } finally {
        loading.value = false
    }
}

onMounted(fetchAccounts)
</script>

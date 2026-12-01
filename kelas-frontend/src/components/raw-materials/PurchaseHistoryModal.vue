<template>
  <AppModal :show="true" :title="`Compras de ${material.name}`" @close="$emit('close')">
    <p v-if="error" role="alert">{{ error }}</p>
    <DataTable
      v-else
      :columns="columns"
      :data="purchases"
      :loading="loading"
    >
      <template #cell-date="{ value }">{{ dateFormat.format(new Date(value)) }}</template>
      <template #cell-totalPrice="{ value }">{{ moneyFormat.format(value) }}</template>
      <template #actions="{ row }">
        <RevertButton
          :key="row.id"
          :record-id="row.id"
          :service="purchaseService"
          confirmation="¿Anular esta compra? Se descontará la materia prima del stock y se compensará el egreso en caja."
          @reverted="onReverted(row.id)"
        />
      </template>
    </DataTable>
    <template #footer>
      <button class="btn" @click="$emit('close')">Cerrar</button>
    </template>
  </AppModal>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import DataTable from '@/components/common/DataTable.vue'
import RevertButton from '@/components/common/RevertButton.vue'
import purchaseService from '@/services/purchaseService'

const props = defineProps({ material: { type: Object, required: true } })
const emit = defineEmits(['close', 'reverted'])
const loading = ref(true)
const purchases = ref([])
const error = ref('')
const columns = [
  { key: 'date', label: 'Fecha' },
  { key: 'quantity', label: 'Cantidad' },
  { key: 'supplier', label: 'Proveedor' },
  { key: 'totalPrice', label: 'Importe' }
]
const dateFormat = new Intl.DateTimeFormat('es-AR', { timeZone: 'UTC' })
const moneyFormat = new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS' })

onMounted(async () => {
  try {
    const { data } = await purchaseService.getByRawMaterial(props.material.id)
    purchases.value = data
  } catch {
    error.value = 'No se pudieron cargar las compras.'
  } finally {
    loading.value = false
  }
})

function onReverted(id) {
  purchases.value = purchases.value.filter(purchase => purchase.id !== id)
  emit('reverted')
}
</script>

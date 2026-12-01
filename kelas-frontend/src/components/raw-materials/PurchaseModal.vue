<template>
  <AppModal :show="show" title="Registrar Compra" @close="$emit('close')">
    <form @submit.prevent="handleSubmit">
      <FormField label="Materia Prima">
        <input
          :value="rawMaterial?.name"
          type="text"
          disabled
        />
      </FormField>

      <div class="form-row">
        <FormField label="Cantidad" :error="formErrors.quantity" :required="true">
          <input
            v-model.number="form.quantity"
            type="number"
            min="0"
            step="any"
            placeholder="Ej: 5"
            :disabled="submitting"
          />
        </FormField>

        <FormField label="Precio Total" :error="formErrors.totalPrice" :required="true">
          <input
            v-model.number="form.totalPrice"
            type="number"
            min="0"
            step="any"
            placeholder="Ej: 15000"
            :disabled="submitting"
          />
        </FormField>
      </div>

      <p v-if="pricePerUnitDisplay" class="price-per-unit">
        Precio por unidad: <strong>{{ pricePerUnitDisplay }}</strong>
      </p>

      <div class="form-row">
        <FormField label="Fecha" :error="formErrors.date" :required="true">
          <input
            v-model="form.date"
            type="date"
            :disabled="submitting"
          />
        </FormField>

        <FormField label="Proveedor">
          <input
            v-model="form.supplier"
            type="text"
            placeholder="Ej: Proveedor SA"
            :disabled="submitting"
          />
        </FormField>
      </div>

      <FormField label="Cuenta de Pago" :error="formErrors.cashAccountId" :required="true">
        <SearchableSelect
          v-model="form.cashAccountId"
          :options="activeCashAccounts.map(account => ({ value: account.id, label: account.name }))"
          label="Cuenta"
          placeholder="Seleccionar..."
          :disabled="submitting"
        />
      </FormField>

      <FormField label="Notas">
        <textarea
          v-model="form.notes"
          placeholder="Observaciones opcionales..."
          rows="3"
          :disabled="submitting"
        ></textarea>
      </FormField>

      <div class="checkbox-field">
        <label class="checkbox-label">
          <input
            v-model="form.skipPriceUpdate"
            type="checkbox"
            :disabled="submitting"
          />
          Excluir del cálculo de costo (compra con descuento especial)
        </label>
      </div>

      <p v-if="formError" class="form-general-error">{{ formError }}</p>
    </form>

    <template #footer>
      <button class="btn" @click="$emit('close')" :disabled="submitting">
        Cancelar
      </button>
      <button
        class="btn btn-primary"
        @click="handleSubmit"
        :disabled="submitting || !isFormValid"
      >
        <span v-if="submitting">Registrando...</span>
        <span v-else>Confirmar</span>
      </button>
    </template>
  </AppModal>
</template>

<script setup>
import SearchableSelect from '@/components/common/SearchableSelect.vue'
import { ref, computed, watch, onMounted } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import FormField from '@/components/common/FormField.vue'
import purchaseService from '@/services/purchaseService'
import cashAccountService from '@/services/cashAccountService'

const props = defineProps({
  show: {
    type: Boolean,
    default: false
  },
  rawMaterial: {
    type: Object,
    default: null
  }
})

const emit = defineEmits(['close', 'purchase-created'])

// State
const cashAccounts = ref([])
const submitting = ref(false)
const formError = ref('')
const formErrors = ref({
  quantity: '',
  totalPrice: '',
  date: '',
  cashAccountId: ''
})

const form = ref({
  quantity: null,
  totalPrice: null,
  date: getTodayDate(),
  supplier: '',
  cashAccountId: '',
  notes: '',
  skipPriceUpdate: false
})

// Computed
const activeCashAccounts = computed(() => {
  return cashAccounts.value.filter(a => a.isActive)
})

const currencyFormatter = new Intl.NumberFormat('es-AR', {
  style: 'currency',
  currency: 'ARS',
  minimumFractionDigits: 2
})

const pricePerUnit = computed(() => {
  const q = form.value.quantity
  const p = form.value.totalPrice
  if (q > 0 && p > 0) {
    return p / q
  }
  return null
})

const pricePerUnitDisplay = computed(() => {
  if (pricePerUnit.value !== null) {
    return currencyFormatter.format(pricePerUnit.value)
  }
  return ''
})

const isFormValid = computed(() => {
  return (
    form.value.quantity > 0 &&
    form.value.totalPrice > 0 &&
    form.value.date !== '' &&
    form.value.cashAccountId !== ''
  )
})

// Methods
function getTodayDate() {
  const now = new Date()
  const year = now.getFullYear()
  const month = String(now.getMonth() + 1).padStart(2, '0')
  const day = String(now.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

function resetForm() {
  form.value = {
    quantity: null,
    totalPrice: null,
    date: getTodayDate(),
    supplier: '',
    cashAccountId: '',
    notes: '',
    skipPriceUpdate: false
  }
  formError.value = ''
  formErrors.value = {
    quantity: '',
    totalPrice: '',
    date: '',
    cashAccountId: ''
  }
}

async function handleSubmit() {
  if (!isFormValid.value || submitting.value) return

  formError.value = ''
  formErrors.value = { quantity: '', totalPrice: '', date: '', cashAccountId: '' }
  submitting.value = true

  const payload = {
    rawMaterialId: props.rawMaterial?.id,
    quantity: form.value.quantity,
    totalPrice: form.value.totalPrice,
    date: form.value.date,
    supplier: form.value.supplier || null,
    cashAccountId: form.value.cashAccountId,
    notes: form.value.notes || null,
    skipPriceUpdate: form.value.skipPriceUpdate
  }

  try {
    await purchaseService.create(payload)
    emit('purchase-created')
    emit('close')
  } catch (err) {
    if (err.response && (err.response.status === 400 || err.response.status === 404)) {
      formError.value = err.response.data?.error || 'Error de validación'
    } else {
      formError.value = 'Ocurrió un error inesperado. Intentá nuevamente.'
    }
  } finally {
    submitting.value = false
  }
}

// Watchers
watch(() => props.show, (newVal) => {
  if (newVal) {
    resetForm()
  }
})

// Lifecycle
onMounted(async () => {
  try {
    const response = await cashAccountService.getAll()
    cashAccounts.value = response.data
  } catch {
    cashAccounts.value = []
  }
})
</script>

<style scoped>
.price-per-unit strong {
  color: var(--color-primary, #5b5bd6);
}

.checkbox-field {
  margin-bottom: 16px;
}

.checkbox-label {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 0.82rem;
  color: var(--color-text-secondary, #6b6b76);
  cursor: pointer;
}

.checkbox-label input[type="checkbox"] {
  width: auto;
  margin: 0;
  cursor: pointer;
}
</style>

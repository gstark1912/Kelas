<template>
  <div class="raw-materials-view">
    <div class="page-header">
      <h1>Materias Primas</h1>
      <button class="btn btn-primary" @click="openCreateModal">
        + Nueva Materia Prima
      </button>
    </div>

    <!-- Filters -->
    <div class="filters-bar">
      <input
        v-model="searchInput"
        type="text"
        placeholder="Buscar materia prima..."
        style="width: 240px"
        @input="onSearchInput"
      />
      <SearchableSelect
        v-model="unitFilter"
        :options="[{ value: '', label: 'Todas las unidades' }, ...validUnits.map(unit => ({ value: unit, label: unit }))]"
        label="Unidad"
        @change="fetchMaterials"
      />
    </div>

    <!-- Table -->
    <DataTable :columns="columns" :data="materials" :loading="loading">
      <template #cell-name="{ value }">
        <span class="fw-600">{{ value }}</span>
      </template>
      <template #cell-currentQuantity="{ value }">
        <span class="num">{{ formatNumber(value) }}</span>
      </template>
      <template #cell-minStock="{ value }">
        <span class="num">{{ formatNumber(value) }}</span>
      </template>
      <template #cell-lastPricePerUnit="{ value }">
        <span class="num">{{ formatPrice(value) }}</span>
      </template>
      <template #cell-status="{ value }">
        <span class="badge" :class="statusBadgeClass(value)">{{ value }}</span>
      </template>
      <template #cell-lastPurchaseDate="{ value }">
        <span class="num">{{ value ? formatDate(value) : '—' }}</span>
      </template>
      <template #actions="{ row }">
        <div class="action-buttons">
          <button class="btn btn-sm btn-primary" @click="openPurchaseModal(row)">Comprar</button>
          <button class="btn btn-sm" @click="openMovementsModal(row)">Historial</button>
          <button class="btn btn-sm" @click="purchaseHistoryMaterial = row">Compras</button>
          <button class="btn btn-sm btn-primary" @click="openAdjustmentModal(row)">Ajustar</button>
          <button class="btn btn-sm" @click="openEditModal(row)">Editar</button>
        </div>
      </template>
    </DataTable>

    <!-- Create/Edit Modal -->
    <AppModal
      :show="showModal"
      :title="isEditing ? 'Editar Materia Prima' : 'Nueva Materia Prima'"
      @close="closeModal"
    >
      <form @submit.prevent="handleSubmit">
        <FormField label="Nombre" :error="formErrors.nombre" :required="true">
          <input
            v-model="form.nombre"
            type="text"
            placeholder="Ej: Cera de Soja"
            :disabled="submitting"
          />
        </FormField>

        <div class="form-row">
          <FormField label="Unidad de Medida" :error="formErrors.unidad" :required="true">
            <SearchableSelect
              v-model="form.unidad"
              :options="validUnits.map(unit => ({ value: unit, label: unit }))"
              label="Unidad de medida"
              placeholder="Seleccionar..."
              :disabled="submitting"
            />
          </FormField>

          <FormField label="Alerta Mínimo de Stock" :error="formErrors.minStock" :required="true">
            <input
              v-model.number="form.minStock"
              type="number"
              min="0"
              step="any"
              placeholder="Ej: 100"
              :disabled="submitting"
            />
          </FormField>
        </div>

        <FormField
          v-if="isEditing"
          label="Precio Vigente"
          :error="formErrors.lastPricePerUnit"
          :required="true"
        >
          <input
            v-model.number="form.lastPricePerUnit"
            type="number"
            min="0"
            step="any"
            placeholder="Ej: 1250"
            :disabled="submitting"
          />
        </FormField>

        <p v-if="formError" class="form-general-error">{{ formError }}</p>
      </form>

      <template #footer>
        <button class="btn" @click="closeModal" :disabled="submitting">
          Cancelar
        </button>
        <button
          class="btn btn-primary"
          @click="handleSubmit"
          :disabled="submitting || !isFormValid"
        >
          <span v-if="submitting">Guardando...</span>
          <span v-else>{{ isEditing ? 'Guardar' : 'Crear' }}</span>
        </button>
      </template>
    </AppModal>

    <!-- Purchase Modal -->
    <PurchaseModal
      :show="showPurchaseModal"
      :raw-material="selectedRawMaterial"
      @close="closePurchaseModal"
      @purchase-created="onPurchaseCreated"
    />

    <PurchaseHistoryModal
      v-if="purchaseHistoryMaterial"
      :material="purchaseHistoryMaterial"
      @close="purchaseHistoryMaterial = null"
      @reverted="onPurchaseReverted"
    />

    <!-- Adjustment Modal -->
    <AdjustmentModal
      :show="showAdjustmentModal"
      :item="selectedAdjustmentMaterial"
      item-type="RawMaterial"
      item-label="Materia Prima"
      @close="closeAdjustmentModal"
      @adjustment-created="onAdjustmentCreated"
    />

    <!-- Stock Movements Modal -->
    <StockMovementsModal
      :show="showMovementsModal"
      :item="selectedMovementsMaterial"
      item-type="RawMaterial"
      @close="closeMovementsModal"
    />

    <!-- Toast -->
    <Transition name="toast">
      <div v-if="notification" class="toast show">
        {{ notification }}
      </div>
    </Transition>
  </div>
</template>

<script setup>
import SearchableSelect from '@/components/common/SearchableSelect.vue'
import { ref, computed, onMounted } from 'vue'
import DataTable from '@/components/common/DataTable.vue'
import AppModal from '@/components/common/AppModal.vue'
import FormField from '@/components/common/FormField.vue'
import rawMaterialService from '@/services/rawMaterialService'
import PurchaseHistoryModal from '@/components/raw-materials/PurchaseHistoryModal.vue'
import PurchaseModal from '@/components/raw-materials/PurchaseModal.vue'
import AdjustmentModal from '@/components/raw-materials/AdjustmentModal.vue'
import StockMovementsModal from '@/components/raw-materials/StockMovementsModal.vue'

// Constants
const validUnits = ['gr', 'kg', 'ml', 'lt', 'unidad', 'cm', 'cm2']

const columns = [
  { key: 'name', label: 'Materia Prima' },
  { key: 'unit', label: 'Unidad' },
  { key: 'currentQuantity', label: 'Stock Actual', class: 'num' },
  { key: 'minStock', label: 'Alerta Mín.', class: 'num' },
  { key: 'lastPricePerUnit', label: 'Precio Vigente', class: 'num' },
  { key: 'status', label: 'Estado' },
  { key: 'lastPurchaseDate', label: 'Última Compra', class: 'num' }
]

// State
const materials = ref([])
const loading = ref(false)
const searchInput = ref('')
const unitFilter = ref('')
let searchTimeout = null

// Purchase modal state
const showPurchaseModal = ref(false)
const selectedRawMaterial = ref(null)
const purchaseHistoryMaterial = ref(null)

// Adjustment modal state
const showAdjustmentModal = ref(false)
const selectedAdjustmentMaterial = ref(null)

// Movements modal state
const showMovementsModal = ref(false)
const selectedMovementsMaterial = ref(null)

// Modal state
const showModal = ref(false)
const isEditing = ref(false)
const editingId = ref(null)
const submitting = ref(false)
const formError = ref('')
const formErrors = ref({ nombre: '', unidad: '', minStock: '', lastPricePerUnit: '' })
const form = ref({
  nombre: '',
  unidad: '',
  minStock: 0,
  lastPricePerUnit: 0
})

// Notification
const notification = ref('')
let notificationTimeout = null

// Computed
const isFormValid = computed(() => {
  const validPrice = !isEditing.value || (
    form.value.lastPricePerUnit !== '' &&
    form.value.lastPricePerUnit != null &&
    Number(form.value.lastPricePerUnit) >= 0
  )

  return (
    form.value.nombre.trim() !== '' &&
    form.value.unidad !== '' &&
    form.value.minStock >= 0 &&
    validPrice
  )
})

// Methods
function statusBadgeClass(status) {
  switch (status) {
    case 'OK': return 'badge-positive'
    case 'Bajo': return 'badge-warning'
    case 'Sin stock': return 'badge-negative'
    default: return 'badge-neutral'
  }
}

function formatNumber(value) {
  if (value == null) return '0'
  return Number(value).toLocaleString('es-AR')
}

function formatPrice(value) {
  if (value == null || value === 0) return '$0'
  return `$${Number(value).toLocaleString('es-AR', { minimumFractionDigits: 2 })}`
}

function formatDate(dateStr) {
  const date = new Date(dateStr)
  return date.toLocaleDateString('es-AR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric'
  })
}

function onSearchInput() {
  if (searchTimeout) clearTimeout(searchTimeout)
  searchTimeout = setTimeout(() => {
    fetchMaterials()
  }, 300)
}

async function fetchMaterials() {
  loading.value = true
  try {
    const filters = {}
    if (searchInput.value.trim()) filters.search = searchInput.value.trim()
    if (unitFilter.value) filters.unit = unitFilter.value
    const response = await rawMaterialService.getAll(filters)
    materials.value = response.data
  } catch (err) {
    materials.value = []
  } finally {
    loading.value = false
  }
}

function openCreateModal() {
  isEditing.value = false
  editingId.value = null
  form.value = { nombre: '', unidad: '', minStock: 0, lastPricePerUnit: 0 }
  formError.value = ''
  formErrors.value = { nombre: '', unidad: '', minStock: '', lastPricePerUnit: '' }
  showModal.value = true
}

function openEditModal(row) {
  isEditing.value = true
  editingId.value = row.id
  form.value = {
    nombre: row.name,
    unidad: row.unit,
    minStock: row.minStock,
    lastPricePerUnit: row.lastPricePerUnit ?? 0
  }
  formError.value = ''
  formErrors.value = { nombre: '', unidad: '', minStock: '', lastPricePerUnit: '' }
  showModal.value = true
}

function closeModal() {
  if (submitting.value) return
  showModal.value = false
}

async function handleSubmit() {
  if (!isFormValid.value || submitting.value) return

  formError.value = ''
  formErrors.value = { nombre: '', unidad: '', minStock: '', lastPricePerUnit: '' }
  submitting.value = true

  const payload = {
    name: form.value.nombre.trim(),
    unit: form.value.unidad,
    minStock: form.value.minStock
  }

  if (isEditing.value) {
    payload.lastPricePerUnit = Number(form.value.lastPricePerUnit)
  }

  try {
    if (isEditing.value) {
      await rawMaterialService.update(editingId.value, payload)
      showNotification('✓ Materia prima actualizada')
    } else {
      await rawMaterialService.create(payload)
      showNotification('✓ Materia prima creada — stock inicial: 0')
    }
    showModal.value = false
    await fetchMaterials()
  } catch (err) {
    if (err.response && err.response.status === 400) {
      formError.value = err.response.data?.error || 'Error de validación'
    } else {
      formError.value = 'Ocurrió un error inesperado. Intentá nuevamente.'
    }
  } finally {
    submitting.value = false
  }
}

function openPurchaseModal(row) {
  selectedRawMaterial.value = { id: row.id, name: row.name }
  showPurchaseModal.value = true
}

function closePurchaseModal() {
  showPurchaseModal.value = false
  selectedRawMaterial.value = null
}

async function onPurchaseCreated() {
  showNotification('✓ Compra registrada exitosamente')
  await fetchMaterials()
}

async function onPurchaseReverted() {
  showNotification('Compra anulada')
  await fetchMaterials()
}

function openAdjustmentModal(row) {
  selectedAdjustmentMaterial.value = { id: row.id, name: row.name, currentQuantity: row.currentQuantity }
  showAdjustmentModal.value = true
}

function closeAdjustmentModal() {
  showAdjustmentModal.value = false
  selectedAdjustmentMaterial.value = null
}

async function onAdjustmentCreated() {
  showNotification('✓ Ajuste registrado exitosamente')
  await fetchMaterials()
}

function openMovementsModal(row) {
  selectedMovementsMaterial.value = { id: row.id, name: row.name }
  showMovementsModal.value = true
}

function closeMovementsModal() {
  showMovementsModal.value = false
  selectedMovementsMaterial.value = null
}

function showNotification(message) {
  notification.value = message
  if (notificationTimeout) clearTimeout(notificationTimeout)
  notificationTimeout = setTimeout(() => {
    notification.value = ''
  }, 2500)
}

// Lifecycle
onMounted(() => {
  fetchMaterials()
})
</script>

<style scoped>
.raw-materials-view {
  font-family: var(--font, -apple-system, BlinkMacSystemFont, 'Inter', 'Segoe UI', sans-serif);
}

.page-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 24px;
}

.page-header h1 {
  font-size: 1.5rem;
  font-weight: 700;
  letter-spacing: -0.3px;
  margin: 0;
}

/* Filters bar specific overrides if any */
.filters-bar {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 20px;
  flex-wrap: wrap;
}

/* Action buttons cell */
.action-buttons {
  display: flex;
  gap: 6px;
  justify-content: flex-end;
}

/* Toast */
.toast {
  position: fixed;
  bottom: 24px;
  right: 24px;
  background: var(--color-text, #1a1a1a);
  color: #fff;
  padding: 12px 20px;
  border-radius: var(--radius, 6px);
  font-size: 0.85rem;
  font-weight: 500;
  box-shadow: var(--shadow-md, 0 4px 12px rgba(0, 0, 0, 0.08));
  z-index: 1000;
}

.toast-enter-active,
.toast-leave-active {
  transition: opacity 0.2s ease, transform 0.2s ease;
}

.toast-enter-from,
.toast-leave-to {
  opacity: 0;
  transform: translateY(8px);
}
</style>

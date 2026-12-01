<template>
  <div class="searchable-select">
    <input
      :id="id"
      ref="input"
      type="text"
      role="combobox"
      aria-autocomplete="list"
      :aria-label="label"
      :aria-expanded="open"
      :aria-controls="listId"
      :aria-activedescendant="open && activeIndex >= 0 ? optionId(activeIndex) : undefined"
      :placeholder="open ? 'Buscar…' : placeholder"
      :value="open ? query : selectedLabel"
      :disabled="disabled"
      :required="required"
      autocomplete="off"
      @focus="selectText"
      @click="show"
      @input="search"
      @blur="close"
      @keydown="onKeydown"
    />
    <span class="chevron" aria-hidden="true"></span>
    <div ref="popup" popover="manual" class="select-popup">
      <ul :id="listId" role="listbox" :aria-label="label">
        <li
          v-for="(option, index) in visibleOptions"
          :id="optionId(index)"
          :key="option.value"
          role="option"
          :aria-selected="option.value === modelValue"
          :aria-disabled="option.disabled || undefined"
          :class="{ active: index === activeIndex }"
          @mousedown.prevent
          @click.prevent.stop="choose(option)"
        >{{ option.label }}</li>
      </ul>
      <p v-if="!visibleOptions.length" role="status" @mousedown.prevent>
        {{ query.trim() ? 'Sin coincidencias' : 'No hay opciones disponibles' }}
      </p>
    </div>
  </div>
</template>

<script setup>
import { computed, nextTick, onBeforeUnmount, ref, useId, watch, watchEffect } from 'vue'
import { filterSelectOptions } from './searchableSelectOptions'

const props = defineProps({
  id: String,
  modelValue: { type: [String, Number], default: '' },
  options: { type: Array, required: true },
  label: { type: String, required: true },
  placeholder: { type: String, default: 'Seleccionar…' },
  disabled: Boolean,
  required: Boolean
})

const emit = defineEmits(['update:modelValue', 'change'])
const listId = `select-${useId()}`
const optionId = index => `${listId}-option-${index}`
const input = ref(null)
const popup = ref(null)
const open = ref(false)
const query = ref('')
const activeIndex = ref(-1)
const selectedLabel = computed(() => props.options.find(option => option.value === props.modelValue)?.label ?? '')
const visibleOptions = computed(() => filterSelectOptions(props.options, query.value))

watch(visibleOptions, () => { activeIndex.value = -1 })
watch(() => props.disabled, disabled => { if (disabled) close() })
watchEffect(() => {
  input.value?.setCustomValidity(props.required && !selectedLabel.value ? 'Seleccioná una opción.' : '')
})

function selectText() {
  if (!open.value) input.value.select()
}

function positionPopup() {
  const bounds = input.value.getBoundingClientRect()
  const below = window.innerHeight - bounds.bottom
  const above = bounds.top
  const placeAbove = below < 200 && above > below
  const width = Math.min(Math.max(bounds.width, 200), window.innerWidth - 16)
  Object.assign(popup.value.style, {
    width: `${width}px`,
    left: `${Math.max(8, Math.min(bounds.left, window.innerWidth - width - 8))}px`,
    top: placeAbove ? 'auto' : `${bounds.bottom + 4}px`,
    bottom: placeAbove ? `${window.innerHeight - above + 4}px` : 'auto',
    maxHeight: `${Math.max(0, Math.min(240, (placeAbove ? above : below) - 8))}px`
  })
}

function show() {
  if (open.value || props.disabled) return
  open.value = true
  positionPopup()
  popup.value.showPopover()
  window.addEventListener('resize', positionPopup)
  window.addEventListener('scroll', positionPopup, true)
}

function close() {
  if (!open.value) return
  open.value = false
  query.value = ''
  activeIndex.value = -1
  popup.value.hidePopover()
  window.removeEventListener('resize', positionPopup)
  window.removeEventListener('scroll', positionPopup, true)
}

function search(event) {
  show()
  query.value = event.target.value
  popup.value.scrollTop = 0
}

function choose(option) {
  if (!option || option.disabled) return
  close()
  if (option.value !== props.modelValue) {
    emit('update:modelValue', option.value)
    emit('change', option.value)
  }
  nextTick(selectText)
}

function onKeydown(event) {
  if (event.isComposing) return
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    event.preventDefault()
    show()
    const step = event.key === 'ArrowDown' ? 1 : -1
    const options = visibleOptions.value
    let index = activeIndex.value < 0 && step < 0 ? options.length : activeIndex.value
    for (index += step; index >= 0 && index < options.length; index += step) {
      if (options[index].disabled) continue
      activeIndex.value = index
      document.getElementById(optionId(index))?.scrollIntoView({ block: 'nearest' })
      break
    }
  } else if (open.value && event.key === 'Enter') {
    event.preventDefault()
    choose(visibleOptions.value[activeIndex.value] ?? visibleOptions.value.find(option => !option.disabled))
  } else if (open.value && event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    close()
    nextTick(selectText)
  }
}

onBeforeUnmount(close)
</script>

<style scoped>
.searchable-select {
  position: relative;
  min-width: 0;
}

.searchable-select input[type="text"] {
  width: 100%;
  padding-right: 30px;
  text-overflow: ellipsis;
}

.chevron {
  position: absolute;
  top: 50%;
  right: 13px;
  width: 7px;
  height: 7px;
  border-right: 1.5px solid currentColor;
  border-bottom: 1.5px solid currentColor;
  transform: translateY(-70%) rotate(45deg);
  pointer-events: none;
}

.select-popup {
  position: fixed;
  inset: auto;
  margin: 0;
  padding: 4px;
  overflow: auto;
  border: 1px solid var(--color-border, #e5e5e7);
  border-radius: var(--radius, 6px);
  background: var(--color-bg, #fff);
  color: var(--color-text, #1a1a1a);
  box-shadow: 0 6px 18px #0002;
  font-size: 0.88rem;
  overscroll-behavior: contain;
}

.select-popup ul {
  list-style: none;
  margin: 0;
  padding: 0;
}

.select-popup li,
.select-popup p {
  margin: 0;
  padding: 7px 9px;
  border-radius: 4px;
}

.select-popup li:not([aria-disabled="true"]) {
  cursor: pointer;
}

.select-popup li:not([aria-disabled="true"]):hover,
.select-popup li.active {
  background: var(--color-bg-hover, #f0efff);
}

.select-popup li[aria-selected="true"] {
  font-weight: 600;
}

.select-popup li[aria-disabled="true"],
.select-popup p {
  opacity: 0.65;
}
</style>

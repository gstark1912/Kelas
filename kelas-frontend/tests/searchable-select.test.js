import assert from 'node:assert/strict'
import { test } from 'node:test'
import { filterSelectOptions } from '../src/components/common/searchableSelectOptions.js'

const options = [
  { value: 'z', label: 'Zapallo' },
  { value: '', label: 'Todos' },
  { value: 'a', label: 'Árbol 10', disabled: true },
  { value: 'b', label: 'Árbol 2' }
]

test('keeps the empty choice first and sorts labels without mutating options', () => {
  assert.deepEqual(filterSelectOptions(options, '').map(option => option.value), ['', 'b', 'a', 'z'])
  assert.equal(options[0].value, 'z')
})

test('matches partial labels regardless of case or accents and preserves disabled choices', () => {
  assert.deepEqual(filterSelectOptions(options, ' RBOL '), [options[3], options[2]])
  assert.deepEqual(filterSelectOptions(options, 'inexistente'), [])
})

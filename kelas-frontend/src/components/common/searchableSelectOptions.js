const collator = new Intl.Collator('es-AR', { sensitivity: 'base', numeric: true })

function normalize(text) {
  return text.toLocaleLowerCase('es-AR').normalize('NFD').replace(/\p{M}/gu, '')
}

export function filterSelectOptions(options, query) {
  const search = normalize(query.trim())
  return options
    .filter(option => normalize(option.label).includes(search))
    .sort((first, second) => {
      if (first.value === '') return second.value === '' ? 0 : -1
      if (second.value === '') return 1
      return collator.compare(first.label, second.label)
    })
}

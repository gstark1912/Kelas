function roundToInteger(amount) {
  const magnitude = Math.abs(amount)
  return Math.sign(amount) * Math.round(magnitude + magnitude * Number.EPSILON)
}

export function isValidMercadoPagoRate(value) {
  const rate = Number(value)
  return Number.isFinite(rate) && rate >= 0 && rate < 100
}

export function calculateMercadoPago(discountedSubtotal, shipping, rate) {
  const netProductCents = roundToInteger(discountedSubtotal * 100)
  // Keep the decimal percentage exact when subtracting a rate close to 100.
  const [coefficient, exponent = '0'] = String(rate).split('e')
  const [whole, fraction = ''] = coefficient.split('.')
  const decimalPlaces = fraction.length - Number(exponent)
  const scale = 10n ** BigInt(Math.max(0, decimalPlaces))
  const rateUnits = BigInt(whole + fraction) * 10n ** BigInt(Math.max(0, -decimalPlaces))
  const remaining = 100n * scale - rateUnits
  const numerator = BigInt(Math.abs(netProductCents)) * 100n * scale
  const grossProductCents = Math.sign(netProductCents) * Number((2n * numerator + remaining) / (2n * remaining))
  return {
    grossIncome: grossProductCents / 100 + shipping,
    channelCostAmount: (grossProductCents - netProductCents) / 100,
    netCollectedAmount: netProductCents / 100 + shipping
  }
}

import test from 'node:test'
import assert from 'node:assert/strict'
import { calculateMercadoPago, isValidMercadoPagoRate } from '../src/components/sales/mercadoPago.js'

test('adds shipping after grossing up the product amount', () => {
  assert.deepEqual(calculateMercadoPago(40000, 6400, 20), {
    grossIncome: 56400,
    channelCostAmount: 10000,
    netCollectedAmount: 46400
  })
})

test('preserves discounted proceeds to the cent with a fractional rate', () => {
  assert.deepEqual(calculateMercadoPago(35999.987, 6400, 13.75), {
    grossIncome: 48139.12,
    channelCostAmount: 5739.13,
    netCollectedAmount: 42399.99
  })
})

test('accepts zero and blank rates and rejects rates outside the supported range', () => {
  assert.equal(isValidMercadoPagoRate(''), true)
  assert.equal(isValidMercadoPagoRate(0), true)
  assert.equal(isValidMercadoPagoRate(-1), false)
  assert.equal(isValidMercadoPagoRate(100), false)
  assert.equal(isValidMercadoPagoRate(101), false)
  assert.equal(calculateMercadoPago(40000, 6400, 0).grossIncome, 46400)
})

test('keeps the decimal commission rate precise near 100%', () => {
  assert.equal(calculateMercadoPago(40000, 6400, 99.999).grossIncome, 4000006400)
})

import test from 'node:test'
import assert from 'node:assert/strict'
import { calculateChannelCharge, isValidChannelRate } from '../src/components/sales/channelCharge.js'

test('adds shipping after grossing up the product amount', () => {
  assert.deepEqual(calculateChannelCharge(40000, 6400, 20), {
    grossIncome: 56400,
    channelCostAmount: 10000,
    netCollectedAmount: 46400
  })
})

test('preserves discounted proceeds to the cent with a fractional rate', () => {
  assert.deepEqual(calculateChannelCharge(35999.987, 6400, 13.75), {
    grossIncome: 48139.12,
    channelCostAmount: 5739.13,
    netCollectedAmount: 42399.99
  })
})

test('accepts zero and blank rates and rejects rates outside the supported range', () => {
  assert.equal(isValidChannelRate(''), true)
  assert.equal(isValidChannelRate(0), true)
  assert.equal(isValidChannelRate(-1), false)
  assert.equal(isValidChannelRate(100), false)
  assert.equal(isValidChannelRate(101), false)
  assert.equal(calculateChannelCharge(40000, 6400, 0).grossIncome, 46400)
})

test('keeps the decimal commission rate precise near 100%', () => {
  assert.equal(calculateChannelCharge(40000, 6400, 99.999).grossIncome, 4000006400)
})

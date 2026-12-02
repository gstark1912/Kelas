import assert from 'node:assert/strict';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StreamableHTTPClientTransport } from '@modelcontextprotocol/sdk/client/streamableHttp.js';

const { KELAS_API_URL, KELAS_API_TOKEN, MCP_AUTH_TOKEN } = process.env;
const mcpUrl = new URL(process.env.MCP_URL ?? 'http://127.0.0.1:3001/mcp');
const serviceHeaders = { Authorization: `KelasIntegration ${KELAS_API_TOKEN}` };
const api = (path, options) => fetch(new URL(path, KELAS_API_URL), options);

assert.equal((await fetch(mcpUrl, { method: 'POST' })).status, 401);
assert.equal((await fetch(mcpUrl, { method: 'POST', headers: { Authorization: `Bearer ${KELAS_API_TOKEN}` } })).status, 401);
assert.equal((await api('/api/products')).status, 401);
assert.equal((await api('/api/products', { headers: serviceHeaders })).status, 200);
assert.equal((await api('/api/products', { headers: { Authorization: `KelasIntegration ${MCP_AUTH_TOKEN}` } })).status, 401);
assert.equal((await api('/api/auth/me', { headers: serviceHeaders })).status, 403);
assert.equal((await api('/api/sales/example/reversal', { headers: serviceHeaders })).status, 403);
assert.equal((await api('/api/products/example/recipe', { method: 'PUT', headers: serviceHeaders })).status, 403);
assert.equal((await api('/api/sales', { method: 'POST', headers: serviceHeaders })).status, 403);

if (process.env.SMOKE_USER_EMAIL && process.env.SMOKE_USER_PASSWORD) {
  const login = await api('/api/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email: process.env.SMOKE_USER_EMAIL, password: process.env.SMOKE_USER_PASSWORD })
  });
  assert.equal(login.status, 200);
  const { token } = await login.json();
  assert.equal((await api('/api/auth/me', { headers: { Authorization: `Bearer ${token}` } })).status, 200);
}

const client = new Client({ name: 'kelas-smoke', version: '1.0.0' });
await client.connect(new StreamableHTTPClientTransport(mcpUrl, {
  requestInit: { headers: { Authorization: `Bearer ${MCP_AUTH_TOKEN}` } }
}));
try {
  const { tools } = await client.listTools();
  assert.equal(tools.length, 17);
  assert.ok(tools.every(tool => tool.annotations?.readOnlyHint));
  async function call(name, args = {}) {
    const result = await client.callTool({ name, arguments: args });
    assert.ok(!result.isError, `${name}: ${result.content[0]?.text}`);
    console.log(`OK ${name}`);
    return JSON.parse(result.content[0].text);
  }
  const { items, truncated } = await call('listar_productos', { limit: 1 });
  assert.equal(items.length, 1);
  assert.equal(typeof truncated, 'boolean');
  const product = await call('detalle_producto', { id: items[0].id });
  assert.ok(Array.isArray(product.recipe));
  await call('listar_movimientos_stock', { itemType: 'FinishedProduct', itemId: items[0].id, limit: 1 });
  const { items: materials } = await call('listar_materias_primas', { limit: 1 });
  assert.ok(materials.length > 0);
  await call('detalle_materia_prima', { id: materials[0].id });
  await call('listar_compras', { rawMaterialId: materials[0].id, limit: 1 });
  for (const [list, detail] of [
    ['listar_ventas', 'detalle_venta'],
    ['listar_lotes_produccion', 'detalle_lote_produccion'],
    ['listar_gastos', 'detalle_gasto'],
    ['listar_cuentas_caja', 'detalle_cuenta_caja']
  ]) {
    const { items: rows } = await call(list, { limit: 1 });
    if (rows.length > 0) await call(detail, { id: rows[0].id });
    else {
      const missing = await client.callTool({ name: detail, arguments: { id: '000000000000000000000000' } });
      assert.equal(missing.isError, true);
      assert.match(missing.content[0].text, /HTTP 404/);
      console.log(`OK ${detail} (registro inexistente, HTTP 404)`);
    }
  }
  await call('resumen_caja');
  await call('listar_movimientos_caja', { limit: 1 });
  await call('gastos_por_categoria', { from: '2026-01-01', to: '2026-12-31', limit: 1 });
} finally {
  await client.close();
}

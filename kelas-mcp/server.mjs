import { createHash, randomUUID, timingSafeEqual } from 'node:crypto';
import { createServer } from 'node:http';
import { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js';
import { StreamableHTTPServerTransport } from '@modelcontextprotocol/sdk/server/streamableHttp.js';
import { z } from 'zod';

const { KELAS_API_URL, KELAS_API_TOKEN, MCP_AUTH_TOKEN, MCP_ALLOWED_ORIGIN } = process.env;
const port = Number(process.env.PORT ?? 3001);
const host = process.env.HOST ?? '127.0.0.1';
const validToken = token => /^[!-~]{32,}$/.test(token ?? '');
if (!KELAS_API_URL || !validToken(KELAS_API_TOKEN) || !validToken(MCP_AUTH_TOKEN)
    || KELAS_API_TOKEN === MCP_AUTH_TOKEN) {
  throw new Error('Configurá KELAS_API_URL y dos tokens distintos de al menos 32 caracteres.');
}
const apiUrl = new URL(KELAS_API_URL);
const privateHost = ['localhost', '127.0.0.1', '[::1]'].includes(apiUrl.hostname)
  || apiUrl.hostname.endsWith('.railway.internal');
if (!(apiUrl.protocol === 'https:' || (privateHost && apiUrl.protocol === 'http:'))
    || apiUrl.username || apiUrl.password || apiUrl.pathname !== '/' || apiUrl.search || apiUrl.hash) {
  throw new Error('KELAS_API_URL debe ser el origen HTTPS de Kelas o un origen HTTP local o privado de Railway.');
}

const id = z.string().regex(/^[a-f\d]{24}$/i).describe('Identificador de Kelas');
const filter = z.string().min(1).max(120).optional();
const dates = { dateFrom: z.string().date().optional(), dateTo: z.string().date().optional() };
const limitField = z.number().int().min(1).max(100).default(25).describe('Máximo de filas en la respuesta');
const tools = [
  ['listar_productos', 'Lista productos, stock y costos estimados', '/api/products', { search: filter }, true],
  ['detalle_producto', 'Consulta un producto y su receta', '/api/products/{id}', { id }],
  ['listar_materias_primas', 'Lista las materias primas', '/api/raw-materials', { search: filter, unit: filter }, true],
  ['detalle_materia_prima', 'Consulta una materia prima', '/api/raw-materials/{id}', { id }],
  ['listar_movimientos_stock', 'Consulta movimientos de stock de un producto o materia prima', '/api/stock-movements',
    { itemType: z.enum(['FinishedProduct', 'RawMaterial']), itemId: id }, true],
  ['listar_compras', 'Lista las compras de una materia prima', '/api/purchases', { rawMaterialId: id }, true],
  ['listar_ventas', 'Lista ventas por fechas, canal o medio de pago', '/api/sales',
    { ...dates, channel: filter, paymentMethod: filter }, true],
  ['detalle_venta', 'Consulta una venta y sus líneas', '/api/sales/{id}', { id }],
  ['listar_lotes_produccion', 'Lista lotes de producción y totales del período', '/api/production-batches',
    { ...dates, productId: id.optional() }, true],
  ['detalle_lote_produccion', 'Consulta un lote y los insumos que consumió', '/api/production-batches/{id}', { id }],
  ['listar_gastos', 'Lista gastos y sus indicadores', '/api/expenses',
    { ...dates, category: filter, cashAccountId: id.optional() }, true],
  ['detalle_gasto', 'Consulta un gasto', '/api/expenses/{id}', { id }],
  ['gastos_por_categoria', 'Consulta los totales de gastos por categoría en un período', '/api/expenses/by-category',
    { from: z.string().date(), to: z.string().date() }, true],
  ['listar_cuentas_caja', 'Lista las cuentas de caja', '/api/cash-accounts', {}, true],
  ['resumen_caja', 'Consulta los saldos de caja', '/api/cash-accounts/summary', {}],
  ['detalle_cuenta_caja', 'Consulta una cuenta de caja', '/api/cash-accounts/{id}', { id }],
  ['listar_movimientos_caja', 'Lista movimientos de caja y totales', '/api/cash-movements',
    { ...dates, type: filter, concept: filter, cashAccountId: id.optional() }, true]
];

function createMcpServer() {
  const server = new McpServer({ name: 'kelas', version: '1.0.0' });
  for (const [name, description, path, fields, isList] of tools) {
    server.registerTool(name, {
      description,
      inputSchema: isList ? { ...fields, limit: limitField } : fields,
      annotations: { readOnlyHint: true, destructiveHint: false, openWorldHint: false }
    }, async ({ id: resourceId, limit, ...query }) => {
      const correlationId = randomUUID();
      const route = resourceId ? path.replace('{id}', resourceId) : path;
      const url = new URL(route, apiUrl);
      for (const [key, value] of Object.entries(query)) {
        if (value !== undefined) url.searchParams.set(key, value);
      }
      try {
        const response = await fetch(url, {
          headers: {
            Authorization: `KelasIntegration ${KELAS_API_TOKEN}`,
            'X-Kelas-Correlation-Id': correlationId
          },
          redirect: 'error',
          signal: AbortSignal.timeout(15000)
        });
        if (!response.ok) {
          await response.body?.cancel();
          console.info(JSON.stringify({ integration: 'mcp-client', operation: name, status: response.status, correlationId }));
          return { isError: true, content: [{ type: 'text', text: `Kelas respondió HTTP ${response.status}.` }] };
        }
        const data = await response.json();
        let result = data;
        if (isList) {
          const items = Array.isArray(data) ? data : data.items;
          result = {
            ...(Array.isArray(data) ? {} : data),
            items: items.slice(0, limit),
            totalItems: items.length,
            truncated: items.length > limit
          };
        }
        console.info(JSON.stringify({ integration: 'mcp-client', operation: name, status: response.status, correlationId }));
        return { content: [{ type: 'text', text: JSON.stringify(result) }] };
      } catch {
        console.warn(JSON.stringify({ integration: 'mcp-client', operation: name, status: 'upstream_error', correlationId }));
        return { isError: true, content: [{ type: 'text', text: 'No se pudo obtener una respuesta de Kelas.' }] };
      }
    });
  }
  return server;
}

const digest = value => createHash('sha256').update(value).digest();
const expectedAuthorization = digest(`Bearer ${MCP_AUTH_TOKEN}`);
createServer(async (request, response) => {
  if (request.url === '/health' && request.method === 'GET') {
    response.writeHead(200).end('ok');
    return;
  }
  if (request.url !== '/mcp') {
    response.writeHead(404).end();
    return;
  }
  response.setHeader('Cache-Control', 'no-store');
  if (request.headers.origin && request.headers.origin !== MCP_ALLOWED_ORIGIN) {
    response.writeHead(403).end();
    return;
  }
  if (!timingSafeEqual(digest(request.headers.authorization ?? ''), expectedAuthorization)) {
    response.writeHead(401, { 'WWW-Authenticate': 'Bearer' }).end();
    return;
  }
  const server = createMcpServer();
  const transport = new StreamableHTTPServerTransport({ sessionIdGenerator: undefined, enableJsonResponse: true });
  response.once('close', () => { void server.close(); });
  try {
    await server.connect(transport);
    await transport.handleRequest(request, response);
  } catch {
    if (!response.headersSent) response.writeHead(500);
    response.end();
  }
}).listen(port, host, () => console.info(`Kelas MCP escuchando en ${host}:${port}`));

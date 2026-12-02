# MCP de Kelas

Servicio de solo lectura con 17 herramientas para consultar productos y recetas, materias primas, stock, compras, ventas, producción, gastos y caja. Los clientes se conectan a `/mcp` por Streamable HTTP. Kelas autoriza cada lectura de la integración en la API.

## Configuración

| Servicio | Variable | Valor |
| --- | --- | --- |
| API de Kelas | `McpIntegration__Token` | Token exclusivo de integración. Si está vacío, la integración queda deshabilitada. |
| MCP | `KELAS_API_TOKEN` | Mismo valor que `McpIntegration__Token`. |
| MCP | `MCP_AUTH_TOKEN` | Otro token, que se configura como Bearer en el cliente MCP. |
| MCP | `KELAS_API_URL` | Origen de la API, por ejemplo `https://api.example.com`, sin el sufijo `/api`. |
| MCP | `HOST` y `PORT` | En local toma `127.0.0.1:3001`. El contenedor escucha en IPv4 e IPv6 y Railway asigna el puerto. |
| MCP | `MCP_ALLOWED_ORIGIN` | Opcional. Origen exacto permitido cuando el cliente envía el encabezado `Origin`. |

Generá cada token con al menos 32 bytes aleatorios. Guardá sus valores en el almacén de secretos de cada entorno. La credencial del cliente da acceso a todas las consultas habilitadas, incluidas recetas, insumos de producción y datos de caja. La integración usa una identidad de servicio compartida y la plataforma conserva sus sesiones JWT.

## Prueba local

1. Confirmá que el MongoDB local de Docker contiene `kelas_prod_observacion` y levantá la API con las variables del [steering de infraestructura](../.kiro/steering/infraestructura.md#pruebas-locales-con-datos-de-observación). En esa terminal agregá `McpIntegration__Token`.
2. En otra terminal, entrá en `kelas-mcp` y ejecutá `npm ci`. Configurá `KELAS_API_URL=http://127.0.0.1:5000`, `KELAS_API_TOKEN` y `MCP_AUTH_TOKEN` como variables de entorno y ejecutá `npm start`.
3. Configurá un cliente Streamable HTTP en `http://127.0.0.1:3001/mcp` con el encabezado `Authorization: Bearer <MCP_AUTH_TOKEN>`. Llamá a `listar_productos` con `{ "limit": 3 }`. Usá un ID devuelto como parámetro de `detalle_producto` para ver la receta.
4. Para repetir la prueba automatizada, ejecutá `npm run smoke` desde `kelas-mcp` con las mismas tres variables del paso 2. Podés cambiar la URL del MCP mediante `MCP_URL`. El script comprueba el bloqueo de escrituras y hace consultas a los datos disponibles. Si configurás también `SMOKE_USER_EMAIL` y `SMOKE_USER_PASSWORD`, verifica el login y perfil por JWT.

Los listados devuelven hasta 25 filas por defecto y hasta 100 por solicitud. `truncated` indica si hubo más resultados. Aplicá los filtros de la herramienta para acotar la consulta. El límite se aplica a la respuesta del MCP y los indicadores de Kelas representan el conjunto filtrado completo. Los endpoints existentes de V1 no ofrecen paginación.

## Railway

1. Desplegá la versión de la API que incluye el soporte de integración y configurá `McpIntegration__Token`.
2. Creá un servicio desde este repo con directorio raíz `/kelas-mcp`. Railway detecta el Dockerfile, que instala las dependencias con `npm ci`. En la configuración del servicio, indicá `/health` como ruta del healthcheck.
3. Configurá los tres valores obligatorios del MCP. Si comparte proyecto y entorno con la API, podés usar `http://<servicio-api>.railway.internal:<puerto-api>` como origen. Para una API pública usá HTTPS.
4. Si el cliente está fuera de Railway, habilitá un dominio HTTPS para el MCP y configurá la URL terminada en `/mcp` con el encabezado Bearer. Esta V1 requiere un cliente que admita encabezados personalizados. Los clientes que requieren OAuth precisan una integración adicional.

Los logs de cada consulta registran la operación, el resultado y el mismo identificador de correlación en el MCP y la API. Para revocar acceso, rotá el token correspondiente en ambos extremos. Para deshabilitar la integración en la API, quitá `McpIntegration__Token`.

[Guía de Railway para servicios MCP remotos](https://railway.com/guides/deploy-remote-mcp-server)

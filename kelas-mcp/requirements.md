# MCP de Kelas V1

## Objetivo

Consultar datos operativos de Kelas desde un asistente mediante un servicio MCP desplegable por separado en Railway. El servicio usa la API de Kelas y permite responder preguntas sobre catálogo, inventario, ventas, producción y caja.

## R1. Consultas de negocio

| Área | Herramientas de V1 |
| --- | --- |
| Productos | Listado y detalle. La propuesta incluye lectura de recetas para los clientes autorizados. |
| Inventario | Listado y detalle de materias primas, movimientos de stock y listado de compras por materia prima. |
| Ventas | Listado y detalle. |
| Producción | Listado, detalle y datos de consumo por lote. |
| Gastos y caja | Listado y detalle de gastos, gastos por categoría, listado y detalle de cuentas, resumen de caja y movimientos de caja. |

1. Cada herramienta tiene parámetros definidos y llama a una operación explícitamente autorizada. La API aplica los permisos a la identidad de servicio incluso cuando la solicitud llega directamente.
2. Las consultas masivas tienen límites. Los listados admiten los filtros de negocio disponibles y avisan cuando el resultado es parcial. Si el endpoint pagina, la herramienta ofrece una forma de continuar.
3. El catálogo de herramientas excluye login, perfil de usuario, diagnóstico interno y vistas previas de reversión. Las nuevas rutas de la API requieren autorización explícita antes de incorporarse.
4. Si se decide reservar la composición de las recetas a la plataforma, la API entrega vistas para el MCP que omiten tanto la receta del detalle de producto como los ingredientes y cantidades por lote. La validación cubre ambas rutas.

## R2. Escrituras reservadas a la plataforma

1. El MCP de V1 permite consultas. La API deniega a la identidad de servicio todas las mutaciones, incluida la edición de recetas y la eliminación de materias primas.
2. Las ventas, compras, gastos, lotes de producción, ajustes, transferencias y reversiones se registran a través de la plataforma. El asistente puede preparar un borrador en la conversación para que el operador lo revise y cargue.

## R3. Credenciales y auditoría

1. La API reconoce una identidad de integración exclusiva, revocable y limitada a las lecturas aprobadas. El JWT del usuario sigue aplicando a la plataforma.
2. Se configuran credenciales independientes para cliente → MCP y MCP → API. En la API, la sección de configuración puede declararse en `appsettings` y los valores sensibles se inyectan por variables de entorno. El MCP requiere sus credenciales antes de aceptar llamadas. No se almacenan valores reales en el repo.
3. Una credencial ausente, inválida o revocada impide el acceso. Un token válido para una frontera no habilita el acceso en la otra.
4. Se registra identidad de cliente o integración, operación, resultado e identificador de correlación. Los registros omiten credenciales, recetas y cuerpos con datos de negocio.

## R4. Railway y pruebas

1. El servicio se aloja en `kelas-mcp/`, usa Streamable HTTP en `/mcp` y escucha en el puerto asignado por Railway. La URL base de la API es configurable por ambiente. Si ambos servicios comparten proyecto y entorno en Railway, el MCP puede usar la red privada para alcanzar la API.
2. El cliente previsto debe conectarse y ejecutar al menos una herramienta antes de habilitar acceso a producción. Para un cliente controlado que admite encabezados, la propuesta inicial usa un Bearer dedicado. Si el cliente requiere OAuth, ese requisito entra en el diseño de la conexión cliente → MCP.
3. Las pruebas cubren acceso válido, rechazo sin credenciales y bloqueo de escrituras directas con la credencial de integración. Las pruebas locales con Kelas usan `kelas_prod_observacion` del MongoDB local de Docker según `.kiro/steering/infraestructura.md`.

## Decisiones para validar

- La propuesta permite consultar recetas e insumos por lote a clientes autorizados y reserva la edición a la plataforma.
- La V1 es de lectura. Una versión futura podría incorporar altas puntuales, como gastos o ventas, con permiso por operación, confirmación explícita, auditoría e idempotencia antes de habilitarlas.
- El primer cliente MCP determina si la autenticación de entrada puede usar un encabezado estático o requiere OAuth.

## Referencias

- API de Kelas en `kelas-backend/Kelas.Api/Controllers/` y configuración de autenticación en `kelas-backend/Kelas.Api/Program.cs`.
- [Guía de Railway para desplegar un MCP remoto](https://railway.com/guides/deploy-remote-mcp-server).

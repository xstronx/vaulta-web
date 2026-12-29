# Plan de trabajo — AhorroPersonal

Sistema para registrar ahorros personales: cuentas, depósitos, retiros, ingresos, pagos (servicios básicos y pagos en general) y metas de ahorro.

**Stack:** ASP.NET Core Web API (.NET 10) · Entity Framework Core · PostgreSQL (Docker) · Angular · Docker Compose

**Estado:** en desarrollo — Fase 5.1 implementada en backend y frontend; continúa el resto de la Fase 9

---

## 1. Fases del proyecto

Las fases están en orden de ejecución. Cada una termina con algo que se puede ejecutar o revisar.

### Fase 0 — Decisiones y preparación
**Objetivo:** cerrar las decisiones técnicas de la sección 2 antes de escribir código.

**Entregables:**
- Decisiones de la sección 2 confirmadas y anotadas en este documento.
- Repositorio Git inicializado con `.gitignore` (.NET, Angular, archivos `.env`).
- Estructura de carpetas acordada (por ejemplo: `backend/`, `frontend/`, `docs/`, `docker-compose.yml`).

### Fase 1 — Infraestructura base
**Objetivo:** levantar la base de datos y una API vacía con un solo comando.

**Entregables:**
- `docker-compose.yml` con PostgreSQL y volumen persistente.
- Proyecto ASP.NET Core Web API creado, con un endpoint de salud (`/health`).
- Conexión de EF Core a PostgreSQL y una primera migración vacía aplicada.
- Variables sensibles (contraseña de BD, clave JWT) en `.env`, con un `.env.example` versionado.

### Fase 2 — Modelo de datos
**Objetivo:** definir las entidades y sus reglas en la base de datos.

**Entregables:**
- Entidades: `Usuario`, `Cuenta`, `Movimiento`, `Categoria`, `Meta`.
- `Movimiento` con tipo (depósito, retiro, ingreso, pago), categoría opcional, descripción, proveedor o pagador, número de referencia y fecha (según la decisión 2.14).
- Relaciones: un usuario tiene muchas cuentas; una cuenta tiene muchos movimientos; un movimiento puede tener una categoría; una meta pertenece a un usuario y a una cuenta (decisión 2.6).
- Restricciones en BD: montos positivos, moneda obligatoria, índices por usuario, por fecha y por categoría.
- Categorías predefinidas cargadas por seed (decisión 2.15).
- Migración inicial aplicada.
- Diagrama entidad-relación en [`docs/MODELO_DE_DATOS.md`](MODELO_DE_DATOS.md).
- Proyecto de pruebas (xUnit + Testcontainers) que verifica cada restricción contra un PostgreSQL real.

### Fase 3 — Autenticación (JWT)
**Objetivo:** registro e inicio de sesión seguros.

**Entregables:**
- `POST /api/auth/registro` y `POST /api/auth/login`.
- Contraseñas guardadas con hash (ASP.NET Core Identity `PasswordHasher` o BCrypt).
- Emisión y validación de JWT; endpoints protegidos con `[Authorize]`.
- Cada consulta filtra por el usuario autenticado (nadie ve datos de otro usuario).
- Pruebas de registro, login correcto, login incorrecto (mismo mensaje exista o no el email), acceso sin token, token vencido, token con otra firma y límite de intentos.
- Todo endpoint exige token por defecto (política de autorización global); los públicos se marcan con `[AllowAnonymous]`.
- Límite de 10 intentos por minuto por IP en registro y login.

### Fase 4 — Cuentas de ahorro
**Objetivo:** CRUD de cuentas con saldo inicial y moneda.

**Entregables:**
- Endpoints para crear, listar, ver, editar y archivar cuentas.
- Validaciones: nombre obligatorio, moneda válida (ISO 4217), saldo inicial ≥ 0.
- Saldo actual expuesto en la respuesta (según la decisión 2.4).
- Pruebas de las validaciones y del aislamiento entre usuarios.
- Solo el nombre es editable: moneda y saldo inicial quedan fijos al crear la cuenta, para no desincronizar el saldo ni el historial.
- Montos con más de 2 decimales se rechazan (400) en lugar de redondearse en silencio.
- La cuenta de otro usuario responde 404 (no 403), para no revelar que existe.

### Fase 5 — Movimientos (depósitos y retiros)
**Objetivo:** registrar movimientos sin permitir saldos negativos.

**Entregables:**
- Endpoints para registrar y listar movimientos de una cuenta (con filtros por fecha y paginación).
- Regla de negocio: un retiro que deje el saldo por debajo de 0 se rechaza con un error claro.
- Control de concurrencia para que dos retiros simultáneos no dejen el saldo negativo.
- Pruebas: depósito, retiro válido, retiro que excede el saldo, retiros simultáneos.
- Respuestas: 422 si el saldo no alcanza, 409 si la cuenta está archivada, 404 si la cuenta es de otro usuario.
- La fecha del movimiento es opcional (por defecto, ahora), puede ser pasada pero no futura.
- La regla "sin saldo negativo" se aplica al saldo **actual**. Un retiro con fecha pasada puede hacer que, mirando solo hasta esa fecha, el saldo histórico parezca negativo; el resumen mensual (Fase 8) debe tenerlo en cuenta.

### Fase 5.1 — Pagos recurrentes
**Objetivo:** crear plantillas de pagos recurrentes y generar sus vencimientos mensuales sin descontar dinero antes de que el pago se confirme.

**Entregables:**
- Modelo de plantilla con cuenta, categoría, monto, día de vencimiento del mes y estado activa/inactiva; migración y endpoints para crear, listar, editar y activar/desactivar plantillas.
- Ejemplos de plantillas: Internet y Plan móvil.
- Cada mes se genera un pago pendiente por plantilla activa. La generación es idempotente: solo puede existir una ocurrencia por plantilla y mes.
- El vencimiento se ajusta al último día del mes cuando el día configurado no existe en ese mes (por ejemplo, día 31 en febrero).
- Una ocurrencia pendiente no crea un movimiento ni modifica el saldo. Desactivar una plantilla evita vencimientos futuros y conserva los ya generados.
- Marcar una ocurrencia como pagada crea el movimiento de tipo Pago y descuenta el saldo en una sola transacción. Si el saldo no alcanza, se rechaza y la ocurrencia permanece pendiente; el saldo nunca queda negativo.
- Pruebas de validación y aislamiento por usuario, generación mensual idempotente, vencimientos de fin de mes, plantilla inactiva, pago pendiente sin impacto en saldo, pago confirmado y saldo insuficiente.
- Los endpoints respetan la propiedad de cuenta/categoría del usuario autenticado y no permiten confirmar dos veces una misma ocurrencia.

### Fase 6 — Ingresos y pagos
**Objetivo:** registrar ingresos (sueldo, ventas, trabajos extra, otros) y pagos de servicios básicos (luz, agua, gas, internet, teléfono) o pagos en general, clasificados por categoría.

**Entregables:**
- Gestión de categorías: predefinidas de ingreso y de pago, más categorías propias del usuario (según la decisión 2.15).
- Registro de un ingreso: suma al saldo de la cuenta elegida.
- Registro de un pago: resta del saldo de la cuenta elegida, con la misma regla de la Fase 5 (no se permite saldo negativo).
- Datos de un pago: categoría, servicio o proveedor, monto, fecha, número de comprobante o referencia (opcional) y nota.
- Datos de un ingreso: categoría, origen o pagador, monto, fecha y nota.
- Listados de ingresos y de pagos con filtros por categoría, cuenta y rango de fechas.
- Pruebas: ingreso, pago válido, pago que excede el saldo, filtros por categoría, categoría de otro usuario rechazada.
- Endpoints: `/api/categorias` (CRUD de propias), `/api/pagos` e `/api/ingresos` (registrar, listar de todas las cuentas y ver uno). Comparten la lógica de saldo de la Fase 5.
- Las categorías no distinguen mayúsculas al detectar repetidos, ni contra las predefinidas ("luz" choca con "Luz"). Las predefinidas no se pueden editar ni eliminar (403); una propia con movimientos no se puede eliminar (409).

### Fase 7 — Metas de ahorro
**Objetivo:** metas con monto objetivo, fecha límite y progreso.

**Entregables:**
- CRUD de metas.
- Cálculo del progreso (monto acumulado / monto objetivo, en %).
- Estado derivado: en curso, cumplida, vencida.
- Pruebas del cálculo de progreso y de los estados.
- El progreso no se guarda: se calcula en cada consulta con el saldo actual de la cuenta (cálculo en `Dominio/ProgresoMeta.cs`, con pruebas unitarias). Una meta cumplida vuelve a "en curso" si el saldo baja.
- Estados: **Cumplida** si el saldo alcanza el objetivo (aunque haya pasado la fecha), **Vencida** si pasó la fecha límite sin alcanzarlo, **EnCurso** en otro caso. La fecha límite es un día válido completo; "hoy" se toma en UTC.
- El porcentaje tiene tope en 100 y se trunca (99.999 % se muestra 99.99 %, no 100 %).
- La cuenta vinculada es fija; no se crean metas en cuentas archivadas ni con fecha límite pasada. Una meta se puede eliminar (no es un registro de dinero).

### Fase 8 — Resumen mensual por cuenta
**Objetivo:** reporte mensual de cada cuenta.

**Entregables:**
- Endpoint `GET /api/cuentas/{id}/resumen?anio=&mes=` con saldo inicial del mes, total depositado, total retirado, total de ingresos, total de pagos y saldo final.
- Desglose de ingresos y pagos por categoría (por ejemplo, cuánto se gastó en servicios básicos en el mes).
- Pruebas con meses sin movimientos y con movimientos en los límites del mes.
- Saldo inicial del mes = saldo inicial de la cuenta + todos los movimientos anteriores al mes. Se verifica que el saldo final de un mes sea el inicial del siguiente, y que el del mes actual coincida con el saldo de la cuenta.
- Parámetro opcional `zona` (IANA, por ejemplo `America/La_Paz`) para que el mes empiece a medianoche local; por defecto UTC. Contempla zonas donde la medianoche del día 1 no existe por cambio de horario.
- Como se aceptan movimientos con fecha pasada, un mes anterior puede mostrar saldo negativo aunque el saldo actual nunca lo haya sido (ver Fase 5).

### Fase 9 — Frontend Angular
**Objetivo:** interfaz para usar todo lo anterior.

**Entregables:**
- Pantallas de registro e inicio de sesión; guardado del token e interceptor HTTP.
- Guard de rutas para páginas protegidas.
- Pantallas de cuentas, movimientos, ingresos, pagos, categorías y metas.
- Formulario rápido de pago de servicio básico (elegir servicio, cuenta y monto).
- Dashboard: saldo total, saldo por cuenta, ingresos vs. pagos del mes, pagos por categoría, progreso de metas y gráfico del resumen mensual.
- Manejo de errores visible para el usuario (por ejemplo, "saldo insuficiente").
- Botón de guardar deshabilitado mientras se envía, para no registrar dos veces el mismo pago.
- Pantalla de Pagos: categoría seleccionada visible y accesible con `aria-pressed`; validación de monto mayor que cero y dentro del saldo disponible, con error bajo el campo y envío deshabilitado si hay errores.
- Mostrar el saldo disponible junto al selector de cuenta; al registrar, dar confirmación, actualizar el saldo sin recargar y limpiar el formulario conservando cuenta y fecha.
- Mostrar el total del historial filtrado por periodo y moneda (un total separado por moneda cuando se incluyen varias cuentas).
- Permitir editar pagos y eliminarlos con confirmación; al eliminar un pago, devolver el monto a la cuenta en una transacción.
- La descripción es obligatoria al elegir la categoría "Otros".
- Crear, editar y activar/desactivar plantillas de pagos recurrentes desde Pagos.
- Sección "Próximos pagos" con las ocurrencias pendientes del mes; marcar una como pagada sigue la transacción y validación de saldo definidas en la Fase 5.1.
- Al abrir "Próximos pagos", generar idempotentemente el mes con `POST /api/pagos-recurrentes/generar?anio=&mes=` y consultar sus pendientes con `GET /api/pagos-recurrentes/pendientes?anio=&mes=`.

**Notas de lo implementado:**
- Nuevo endpoint `GET /api/resumen?anio=&mes=&zona=` para el dashboard: agrupa por moneda (no se suman monedas distintas) el saldo total de las cuentas activas, los totales del mes (incluye movimientos de cuentas archivadas), el desglose por categoría y los últimos 6 meses. Con pruebas de integración.
- Angular 22 con componentes standalone, signals (la app no usa zone.js) y rutas con carga diferida. Chart.js se registra dentro del dashboard, así que solo se descarga al abrirlo.
- El navegador envía su zona horaria (`Intl`) a los resúmenes, para que el mes empiece a medianoche local.
- Una fecha distinta de hoy en los formularios se envía como las 12:00 locales de ese día, para que no cambie de día al pasar a UTC.
- Pagos e ingresos comparten una página (la ruta indica el tipo). Las categorías se eligen con botones, así un pago de luz o agua son dos clics más el monto. `?cuenta=<id>` preselecciona la cuenta desde su detalle.
- Si la API responde 401 (token vencido), se cierra la sesión y se vuelve al login con un aviso.
- Solo tema claro.
- Pruebas unitarias con Vitest (sesión, interceptor, guards y formato de errores y fechas).

### Fase 10 — Integración, documentación y portafolio
**Objetivo:** dejar el proyecto listo para mostrar.

**Entregables:**
- `docker compose up` levanta base de datos, API y frontend.
- Documentación de la API (Swagger/OpenAPI o Scalar).
- Datos de ejemplo (seed) para la demo, con ingresos y pagos de varios meses.
- README completo: instalación, capturas y decisiones técnicas.
- (Opcional) Pipeline de CI que compile y ejecute las pruebas.

---

## 2. Decisiones técnicas (confirmadas el 2026-12-23)

| # | Decisión | Elegido | Motivo |
|---|----------|---------|--------|
| 2.1 | Tipo de identificador | **`Guid` v7** (`Guid.CreateVersion7()`) | No expone cuántos registros hay; se ordena por fecha y no degrada los índices como un Guid aleatorio. |
| 2.2 | Cómo guardar montos | **`decimal` en C#, `numeric(18,2)` en PostgreSQL** | Sin errores de redondeo. Nunca `double`/`float`. |
| 2.3 | Monedas | **Una moneda por cuenta, sin conversión** | El resumen y el dashboard agrupan por moneda. La conversión queda como mejora futura. |
| 2.4 | Saldo de la cuenta | **Guardado en la cuenta, actualizado en la misma transacción que el movimiento** | Implementado (Fase 5) con un `UPDATE` atómico y condicional (`saldo_actual = saldo_actual + delta WHERE saldo_actual + delta >= 0`): PostgreSQL bloquea la fila y reevalúa la condición, así que no hace falta reintentar. El token `xmin` protege las demás ediciones de la cuenta. Los movimientos son la fuente para auditar. |
| 2.5 | Editar o borrar movimientos | **Pagos editables y eliminables; depósitos, retiros e ingresos no** | Eliminar un pago devuelve su monto a la cuenta en la misma transacción. Los demás movimientos se corrigen con un movimiento inverso. Las ocurrencias recurrentes pendientes se pueden cancelar sin afectar el saldo. |
| 2.6 | Progreso de una meta | **Vinculada a una cuenta: progreso = saldo de la cuenta / monto objetivo** | Es la opción más simple; no agrega entidades. |
| 2.7 | Fechas y zona horaria | **`timestamptz` en UTC** | El frontend convierte a la hora local. Define en qué mes cae un movimiento. |
| 2.8 | JWT | **Solo access token (60 min)** | Refresh token como mejora futura. |
| 2.9 | Dónde guarda el token el frontend | **`localStorage`** | Más simple para empezar. Migrar a cookie `HttpOnly` queda como mejora futura de seguridad. |
| 2.10 | Borrado de cuentas | **Archivado (soft delete)** | No se pierde el historial de movimientos. |
| 2.11 | Arquitectura del backend | **Un solo proyecto organizado por carpetas** (por funcionalidad) | Suficiente para este tamaño. Se puede separar en varios proyectos más adelante. |
| 2.12 | Pruebas | **xUnit + Testcontainers con PostgreSQL** | La concurrencia y los tipos de PostgreSQL no se prueban bien con una base en memoria. |
| 2.13 | Angular y gráficos | **Angular: última versión estable al iniciar la Fase 9. Gráficos: Chart.js, usado directamente** | Chart.js es liviano y cubre barras, tortas y líneas, que es lo que pide el dashboard. *Cambio en la Fase 9:* sin `ng2-charts`, porque exigía `@angular/cdk` y no aportaba nada para un solo gráfico. |
| 2.14 | Cómo se guardan ingresos y pagos | **Como movimientos de una cuenta, con tipo y categoría** | El saldo siempre coincide con lo registrado. Todo pago sale de una cuenta. |
| 2.15 | Categorías | **Predefinidas + del usuario** | Pago: luz, agua, gas, internet, teléfono, alquiler, otros. Ingreso: sueldo, trabajo extra, ventas, otros. |
| 2.16 | Pagos recurrentes y vencimientos | **Plantillas y ocurrencias mensuales** | Una plantilla define cuenta, categoría, monto, día de vencimiento y estado activa/inactiva. Se genera como máximo una ocurrencia por mes; queda pendiente sin afectar el saldo hasta confirmarla como pagada. |
| 2.17 | Depósito vs. ingreso | **Se mantienen los cuatro tipos** | Depósito = dinero que muevo a mis ahorros; ingreso = dinero que recibo. Retiro = dinero que saco de mis ahorros; pago = dinero que gasto. |
| 2.18 | Confirmar un pago recurrente | **Movimiento Pago y saldo en una sola transacción** | La ocurrencia pendiente no es un movimiento financiero. Al confirmarla se crea el pago y se descuenta el saldo en la misma transacción; si el saldo no alcanza, no se modifica ninguno de los dos registros. |

### Mejoras futuras (fuera del alcance inicial)
- Recordatorios de vencimiento de pagos recurrentes.
- Conversión entre monedas.
- Refresh token y token en cookie `HttpOnly`.
- Separar el backend en varios proyectos (Clean Architecture).

### Estructura del repositorio

```
Sistema Ahorro Personal/
├── backend/            API ASP.NET Core (Fase 1)
├── frontend/           Aplicación Angular (Fase 9)
├── docs/               Plan de trabajo, diagramas
├── .gitignore
├── .gitattributes
└── README.md
```

Desde la Fase 1 también: `docker-compose.yml`, `.env.example` (versionado) y `.env` (local, ignorado por Git). El backend vive en `backend/src/AhorroPersonal.Api`, con la solución `backend/AhorroPersonal.slnx` y `dotnet-ef` como herramienta local (`backend/dotnet-tools.json`).

---

## 3. Riesgos

| Riesgo | Impacto | Mitigación |
|--------|---------|------------|
| Dos retiros o pagos simultáneos dejan el saldo negativo | Alto: rompe la regla principal | Transacción + control de concurrencia (decisión 2.4) y una prueba específica. |
| Se genera dos veces el mismo vencimiento o se confirma dos veces | Alto: duplicaría un pago o su descuento | Clave única por plantilla y mes, confirmación idempotente y transacción; pruebas de generación y confirmación concurrentes (Fase 5.1). |
| Errores de redondeo en montos | Alto: saldos incorrectos | `decimal` / `numeric` (decisión 2.2). |
| Un usuario accede a datos (o categorías) de otro | Alto: fuga de datos | Filtrar siempre por el usuario del token; pruebas de aislamiento en cada fase. |
| Clave JWT o contraseña de BD subidas al repositorio | Alto en un repo público | `.env` en `.gitignore`, solo `.env.example` versionado. |
| Mismo pago registrado dos veces (doble clic, reintento) | Medio: saldo menor al real | Botón deshabilitado mientras se envía e idempotencia en la API. Los pagos eliminados devuelven el saldo de forma transaccional (decisión 2.5). |
| Confusión entre depósito/ingreso y retiro/pago | Medio: datos mal clasificados y resúmenes confusos | Definir la diferencia en la decisión 2.17 antes de la Fase 2. |
| Movimientos asignados al mes equivocado en el resumen | Medio | Fechas en UTC (decisión 2.7) y pruebas en los límites del mes. |
| Mezclar monedas en totales del dashboard | Medio | Agrupar siempre por moneda (decisión 2.3). |
| Paquetes aún no compatibles con .NET 10 | Medio | Verificar versiones de Npgsql y librerías de JWT al iniciar la Fase 1. |
| CORS y URLs distintas entre desarrollo y Docker | Bajo | Configurar CORS y URL de la API por entorno desde la Fase 1. |
| Alcance que crece (pagos recurrentes, conversión de monedas, notificaciones) | Medio: retrasa la entrega | Anotar ideas en una lista de mejoras futuras y no incluirlas hasta terminar la Fase 10. |

---

## 4. Dependencias entre fases

```
Fase 0 ─► 1 ─► 2 ─► 3 ─► 4 ─► 5 ─┬─► 5.1 (Pagos recurrentes)
                                  ├─► 6 (Ingresos y pagos) ─► 8 (Resumen mensual)
                                  └─► 7 (Metas)
                    Fases 3..8 + 5.1 ─► 9 (Angular) ─► 10 (Integración)
```

- **Fase 1** necesita las decisiones de la Fase 0 (estructura de carpetas, variables de entorno).
- **Fase 2** necesita la conexión a la base de la Fase 1 y las decisiones 2.1, 2.2, 2.4, 2.6, 2.7, 2.10, 2.14, 2.15 y 2.17.
- **Fase 3** necesita la entidad `Usuario` de la Fase 2.
- **Fase 4** necesita la autenticación de la Fase 3 (cada cuenta pertenece al usuario del token).
- **Fase 5** necesita las cuentas de la Fase 4.
- **Fase 5.1** necesita cuentas de la Fase 4, categorías predefinidas de la Fase 2 y la lógica transaccional/concurrente de movimientos de la Fase 5.
- **Fase 6** reutiliza la lógica de saldo y concurrencia de la Fase 5; un pago es un retiro con categoría y un ingreso es un depósito con categoría.
- **Fase 7** necesita los movimientos de la Fase 5; puede hacerse en paralelo con la Fase 6.
- **Fase 8** necesita las Fases 5 y 6, porque el resumen incluye ingresos y pagos por categoría.
- **Fase 9** puede empezar con login y cuentas apenas terminen las Fases 3 y 4, y crecer a medida que se terminan las fases del backend. Pagos recurrentes y "Próximos pagos" necesitan la Fase 5.1; el dashboard necesita las Fases 6, 7 y 8.
- **Fase 10** necesita todo lo anterior.

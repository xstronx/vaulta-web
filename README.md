# AhorroPersonal

Sistema web para registrar ahorros personales: cuentas de ahorro, depósitos, retiros, ingresos, pagos de servicios y metas de ahorro, con un resumen mensual por cuenta y un dashboard.

> **Estado actual:** en desarrollo — Fase 9 (frontend en Angular) terminada. Ver [docs/PLAN_DE_TRABAJO.md](docs/PLAN_DE_TRABAJO.md).

## Funcionalidades

- Registro e inicio de sesión con JWT.
- Cuentas de ahorro con saldo inicial y moneda.
- Depósitos y retiros, sin permitir saldos negativos.
- Registro de ingresos (sueldo, ventas, trabajos extra, etc.).
- Registro de pagos de servicios básicos (luz, agua, gas, internet, teléfono) y pagos en general, por categoría.
- Metas de ahorro con monto objetivo, fecha límite y progreso.
- Resumen mensual por cuenta.
- Dashboard en Angular.

## Stack

| Capa | Tecnología |
|------|------------|
| Backend | ASP.NET Core Web API (.NET 10) |
| Acceso a datos | Entity Framework Core |
| Base de datos | PostgreSQL (en Docker) |
| Frontend | Angular 22 (componentes standalone, signals) y Chart.js |
| Orquestación | Docker Compose |

## Instalación

### Requisitos
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (con Docker Compose)
- Para desarrollar el backend sin Docker: [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0)
- Para el frontend: [Node.js](https://nodejs.org/) 22 o superior (con npm)

### Levantar todo con Docker

```bash
cp .env.example .env      # luego cambia las contraseñas en .env
docker compose up -d --build
```

- API: http://localhost:8080
- Estado de la API y la base de datos: http://localhost:8080/health
- Documento OpenAPI: http://localhost:8080/openapi/v1.json

Las migraciones se aplican solas al iniciar la API.

### Ejecutar el backend en local (sin Docker para la API)

```bash
docker compose up -d db
cd backend
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:Default" \
  "Host=localhost;Port=5432;Database=ahorro_personal;Username=ahorro_app;Password=<POSTGRES_PASSWORD del .env>" \
  --project src/AhorroPersonal.Api
dotnet user-secrets set "Jwt:Clave" "<JWT_CLAVE del .env>" --project src/AhorroPersonal.Api
dotnet run --project src/AhorroPersonal.Api
```

La API queda en http://localhost:5252. El archivo `backend/src/AhorroPersonal.Api/AhorroPersonal.Api.http` tiene ejemplos de registro, login y peticiones con token.

### Ejecutar el frontend

Con la API corriendo en Docker (puerto 8080):

```bash
cd frontend
npm install
npm start
```

Abre http://localhost:4200. El servidor de desarrollo reenvía `/api` a `http://localhost:8080` (ver `frontend/proxy.conf.json`); si usas la API local en el puerto 5252, cambia ese archivo.

Pantallas: resumen (dashboard), cuentas y su detalle (depósitos, retiros, historial y resumen mensual), pagos, ingresos, metas y categorías.

## API

| Método | Ruta | Autenticación | Descripción |
|--------|------|---------------|-------------|
| GET | `/health` | No | Estado de la API y la base de datos |
| POST | `/api/auth/registro` | No | Crea un usuario y devuelve un token |
| POST | `/api/auth/login` | No | Devuelve un token (válido 60 minutos) |
| GET | `/api/auth/yo` | Sí | Datos del usuario del token |
| GET | `/api/cuentas?incluirArchivadas=false` | Sí | Cuentas del usuario, ordenadas por nombre |
| GET | `/api/cuentas/{id}` | Sí | Una cuenta |
| POST | `/api/cuentas` | Sí | Crea una cuenta (`nombre`, `moneda` ISO 4217, `saldoInicial`) |
| PUT | `/api/cuentas/{id}` | Sí | Cambia el nombre (moneda y saldo inicial son fijos) |
| POST | `/api/cuentas/{id}/archivar` | Sí | Archiva la cuenta (no se borra) |
| POST | `/api/cuentas/{id}/desarchivar` | Sí | La vuelve a activar |
| POST | `/api/cuentas/{id}/movimientos` | Sí | Registra un depósito o retiro (`tipo`, `monto`, `fecha` opcional, `descripcion`) |
| GET | `/api/cuentas/{id}/movimientos` | Sí | Movimientos paginados; filtros `desde`, `hasta`, `tipo`, `pagina`, `tamanoPagina` |
| GET | `/api/cuentas/{id}/movimientos/{movimientoId}` | Sí | Un movimiento |
| GET | `/api/categorias?tipo=Pago` | Sí | Categorías predefinidas y propias (filtro opcional `Ingreso` o `Pago`) |
| POST | `/api/categorias` | Sí | Crea una categoría propia (`nombre`, `tipo`) |
| PUT | `/api/categorias/{id}` | Sí | Renombra una categoría propia |
| DELETE | `/api/categorias/{id}` | Sí | Elimina una categoría propia sin movimientos |
| POST | `/api/pagos` | Sí | Registra un pago (`cuentaId`, `categoriaId`, `monto`, `fecha`, `contraparte`, `referencia`, `descripcion`) |
| GET | `/api/pagos` | Sí | Pagos de todas las cuentas; filtros `cuentaId`, `categoriaId`, `desde`, `hasta`, paginación |
| GET | `/api/pagos/{id}` | Sí | Un pago |
| POST | `/api/ingresos` | Sí | Registra un ingreso (mismos campos que un pago) |
| GET | `/api/ingresos` | Sí | Ingresos de todas las cuentas, con los mismos filtros |
| GET | `/api/ingresos/{id}` | Sí | Un ingreso |
| GET | `/api/metas?estado=EnCurso` | Sí | Metas con su progreso, por fecha límite (filtro opcional `EnCurso`, `Cumplida`, `Vencida`) |
| GET | `/api/metas/{id}` | Sí | Una meta con su progreso |
| POST | `/api/metas` | Sí | Crea una meta (`cuentaId`, `nombre`, `montoObjetivo`, `fechaLimite`) |
| PUT | `/api/metas/{id}` | Sí | Cambia nombre, monto objetivo y fecha límite |
| DELETE | `/api/metas/{id}` | Sí | Elimina la meta (la cuenta no cambia) |
| GET | `/api/cuentas/{id}/resumen?anio=2026&mes=11&zona=America/La_Paz` | Sí | Resumen mensual: saldo inicial y final, totales por tipo y desglose por categoría. Sin `anio`/`mes`, el mes actual; `zona` (IANA) es opcional, por defecto UTC |
| GET | `/api/resumen?anio=2026&mes=11&zona=America/La_Paz` | Sí | Resumen de todas las cuentas agrupado por moneda: saldo total, totales del mes, desglose por categoría y los últimos 6 meses (usado por el dashboard) |

Todos los endpoints exigen token (`Authorization: Bearer <token>`) salvo los marcados con "No". Registro y login aceptan 10 intentos por minuto por IP. La cuenta de otro usuario responde 404, igual que una que no existe.

Un retiro que dejaría la cuenta en negativo responde **422 Saldo insuficiente**; una cuenta archivada responde **409**. Los movimientos no se editan ni se borran: un error se corrige con un movimiento inverso.

### Migraciones

```bash
cd backend
dotnet ef migrations add <Nombre> -p src/AhorroPersonal.Api -o Data/Migrations
dotnet ef database update -p src/AhorroPersonal.Api
```

### Pruebas

Requieren Docker abierto: cada ejecución levanta un PostgreSQL temporal con Testcontainers.

```bash
cd backend
dotnet test
```

Pruebas unitarias del frontend (Vitest):

```bash
cd frontend
npm test -- --watch=false
```

## Capturas

Datos de demostración.

**Resumen (dashboard)**

![Dashboard](docs/capturas/dashboard.png)

**Pagos de servicios**

![Pagos](docs/capturas/pagos.png)

**Detalle de una cuenta** (un retiro mayor al saldo se rechaza)

![Detalle de cuenta](docs/capturas/cuenta-detalle.png)

**Vista móvil**

<img src="docs/capturas/movil.png" alt="Vista móvil" width="300" />

## Documentación

- [Plan de trabajo](docs/PLAN_DE_TRABAJO.md)
- [Modelo de datos](docs/MODELO_DE_DATOS.md)

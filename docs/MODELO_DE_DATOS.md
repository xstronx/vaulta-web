# Modelo de datos — AhorroPersonal

Base de datos PostgreSQL 18. Tablas y columnas en `snake_case`. Identificadores `uuid` (Guid v7, generados por la API). Montos en `numeric(18,2)`. Fechas en `timestamptz` (UTC).

## Diagrama entidad-relación

```mermaid
erDiagram
    usuarios ||--o{ cuentas : "tiene"
    usuarios ||--o{ categorias : "crea (propias)"
    usuarios ||--o{ metas : "define"
    cuentas ||--o{ movimientos : "registra"
    cuentas ||--o{ metas : "mide el progreso de"
    categorias |o--o{ movimientos : "clasifica"

    usuarios {
        uuid id PK
        varchar(100) nombre
        varchar(254) email UK "en minúsculas"
        varchar(500) password_hash
        timestamptz fecha_creacion
    }

    cuentas {
        uuid id PK
        uuid usuario_id FK
        varchar(100) nombre
        char(3) moneda "ISO 4217"
        numeric saldo_inicial ">= 0"
        numeric saldo_actual ">= 0"
        boolean archivada
        timestamptz fecha_creacion
        xid xmin "concurrencia"
    }

    movimientos {
        uuid id PK
        uuid cuenta_id FK
        varchar(20) tipo "Deposito | Retiro | Ingreso | Pago"
        numeric monto "> 0"
        timestamptz fecha "fecha de la operación"
        uuid categoria_id FK "solo Ingreso y Pago"
        varchar(250) descripcion
        varchar(150) contraparte "proveedor o pagador"
        varchar(100) referencia "comprobante"
        timestamptz fecha_registro
    }

    categorias {
        uuid id PK
        uuid usuario_id FK "null = predefinida"
        varchar(50) nombre
        varchar(20) tipo "Ingreso | Pago"
    }

    metas {
        uuid id PK
        uuid usuario_id FK
        uuid cuenta_id FK
        varchar(100) nombre
        numeric monto_objetivo "> 0"
        date fecha_limite
        timestamptz fecha_creacion
    }
```

## Reglas que aplica la base de datos

| Tabla | Regla | Restricción |
|-------|-------|-------------|
| usuarios | Email único | `ix_usuarios_email` |
| usuarios | Email en minúsculas | `ck_usuarios_email_minusculas` |
| cuentas | Saldo inicial y saldo actual nunca negativos | `ck_cuentas_saldo_inicial_no_negativo`, `ck_cuentas_saldo_actual_no_negativo` |
| cuentas | Moneda de 3 letras mayúsculas | `ck_cuentas_moneda_iso` |
| cuentas | Dos actualizaciones simultáneas no se pisan | Token de concurrencia `xmin` |
| movimientos | Monto mayor que 0 | `ck_movimientos_monto_positivo` |
| movimientos | Ingresos y pagos con categoría; depósitos y retiros sin ella | `ck_movimientos_categoria_segun_tipo` |
| categorias | Sin nombres repetidos por usuario y tipo (ni entre las predefinidas) | `ix_categorias_usuario_id_tipo_nombre` (`NULLS NOT DISTINCT`) |
| metas | Monto objetivo mayor que 0 | `ck_metas_monto_objetivo_positivo` |
| todas | Nada se borra en cascada | Claves foráneas `ON DELETE RESTRICT` |

Todas estas reglas tienen una prueba en `backend/tests/AhorroPersonal.Api.Tests/Datos/ModeloDeDatosTests.cs`, contra un PostgreSQL real (Testcontainers).

## Reglas que aplica la API (fases siguientes)

Estas reglas cruzan tablas o dependen del usuario autenticado, así que las valida la API:

- La categoría de un movimiento debe ser del tipo correcto (una categoría de pago no sirve para un ingreso) y debe ser predefinida o del mismo usuario. **Fase 6 — implementado**
- La cuenta de una meta debe pertenecer al mismo usuario de la meta. **Fase 7 — implementado**
- Cada consulta filtra por el usuario del token. **Implementado desde la Fase 3**
- Al registrar un movimiento se actualiza `saldo_actual` en la misma transacción. **Fase 5 — implementado**

## Categorías predefinidas

| Tipo | Categorías |
|------|------------|
| Pago | Luz, Agua, Gas, Internet, Teléfono, Alquiler, Otros |
| Ingreso | Sueldo, Trabajo extra, Ventas, Otros |

Se cargan con la migración `Inicial`, con identificadores fijos.

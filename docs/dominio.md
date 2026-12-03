# Mapa del dominio

Actualizado: 2026-12-02 · commit: ola 6 · Rutas relativas a `src/Proyecto.Api/`. Las marcadas *(a crear)* todavía no
existen.

## Entidades

| Entidad | Qué es | Dónde vive |
|---|---|---|
| Usuario | Cuenta de Identity. Rol `Cliente` o `Administrador`. | `Models/Usuario.cs`; reglas en `Services/AuthService.cs` y `Services/CuitValidador.cs` |
| Turno | Pedido de visita e instalación para una fecha. | `Models/Turno.cs`; reglas en `Services/TurnoService.cs` y `Services/CalendarioTurnos.cs`; datos en `Repositories/TurnoRepository.cs` |
| EstadoTurno | Enumeración de estados del turno (en la base, como texto). | `Models/EstadoTurno.cs` |

### Usuario

| Dato | Obligatorio | Regla |
|---|---|---|
| Email | Sí | Es el usuario de login. Único. No se confirma (el hosting no manda mails). |
| Contraseña | Sí | Mínimo 8 caracteres. Identity la guarda hasheada. |
| Nombre y apellido | Sí (cliente) | |
| CUIT/CUIL | Sí (cliente) | 11 dígitos, dígito verificador válido, **único**. Se guarda sin guiones. El admin no tiene (vacío en la base; el índice único ignora los vacíos). |
| Teléfono | Sí (cliente) | |
| Rol | Sí | `Cliente` al registrarse. `Administrador` solo por la semilla inicial. |

### Turno

| Dato | Obligatorio | Regla |
|---|---|---|
| Código de seguimiento | Sí | 8 caracteres al azar de `ABCDEFGHJKLMNPQRSTUVWXYZ23456789` (sin 0/O/1/I), se muestra `XXXX-XXXX`. Único. |
| Cliente | Sí | El usuario que lo pidió. |
| Fecha | Sí | Ver reglas de fecha. |
| Dirección | Sí | |
| Localidad | Sí | |
| Observaciones | No | Máximo 500 caracteres. |
| Estado | Sí | Empieza en `En espera`. |
| Creado / actualizado | Sí | Fecha y hora de alta y del último cambio de estado. |

## Estados del turno

```
En espera → En presupuesto → Confirmado → Instalado
     └───────────┴──────────────┴──→ Cancelado
```

- **Solo avanza.** El admin puede saltar pasos hacia adelante (ej. `En espera → Confirmado`), nunca volver atrás.
- **Activos:** `En espera`, `En presupuesto` y `Confirmado`. **Finales:** `Instalado` y `Cancelado`; no cambian más.
- **Cancelado libera la fecha.** Instalado la mantiene ocupada (ya se usó ese día).
- **`Instalado` solo desde la fecha del turno** (hoy o antes, en hora de Argentina): no se marca instalado algo que
  todavía no se hizo.
- Quién mueve el estado: el **admin**, cualquier transición válida. El **cliente**, solo a `Cancelado` y solo su turno
  activo.

## Reglas que no se rompen

1. **Un turno por fecha.** No puede haber dos turnos no cancelados en la misma fecha. Se controla en el servicio y en la
   base con un índice único filtrado (`IX_Turnos_Fecha_NoCancelado`: `Fecha` donde `Estado <> Cancelado`). La base es la puerta final ante dos pedidos
   simultáneos.
2. **Un turno activo por cliente.** No puede pedir otro mientras tenga uno `En espera`, `En presupuesto` o
   `Confirmado`. También con índice único filtrado (`IX_Turnos_Cliente_Activo`).
3. **Fechas pedibles:** lunes a viernes, desde mañana hasta 60 días, en hora de Argentina. Una fecha tomada **no se
   puede elegir** (el calendario la muestra deshabilitada y la API la rechaza igual).
4. **Transiciones válidas solamente** (ver Estados). La única puerta para cambiar el estado es `TurnoService.Aplicar`
   (la usan el admin, `CambiarEstado`, y el cliente, `Cancelar`); las reglas están en `Services/TransicionesTurno.cs`. El cambio se guarda solo si el estado sigue siendo el que
   se leyó: dos cambios al mismo tiempo no se pisan.
5. **La consulta pública no muestra datos personales:** solo fecha y estado (`ConsultaRespuesta` no tiene otros campos).
   Tiene límite de consultas por IP (`Services/LimiteConsulta.cs`).
6. **Un cliente solo ve y cancela sus propios turnos.** El admin ve todos.

## Flujos

| Flujo | Quién | Resumen | Ola |
|---|---|---|---|
| Registrarse | Visitante | Email, contraseña, nombre, CUIT, teléfono → cuenta `Cliente` con sesión iniciada. `POST /api/auth/registro` | 2 ✔ |
| Iniciar sesión | Cliente / admin | Email y contraseña → JWT de 60 min; 5 fallos bloquean 15 min. `POST /api/auth/login` | 2 ✔ |
| Solicitar turno | Cliente | Elige fecha libre en el calendario, completa dirección → turno `En espera` con código. `GET /api/turnos/disponibilidad`, `POST /api/turnos` | 3 ✔ |
| Ver mis turnos | Cliente | Lista con código, fecha y estado, del más nuevo al más viejo. `GET /api/turnos/mios` | 4 ✔ |
| Cancelar turno | Cliente | Su turno activo → `Cancelado`, la fecha se libera. Uno ajeno da 404 (como inexistente). `POST /api/turnos/{codigo}/cancelar` | 4 ✔ |
| Ver todos los turnos | Admin | Lista con datos del cliente, filtrable por estado (uno, activos o todos). `GET /api/admin/turnos?estado=` | 5 ✔ |
| Cambiar estado | Admin | Transición válida; si el turno cambió mientras tanto, 409. `PUT /api/admin/turnos/{id}/estado` | 5 ✔ |
| Consultar estado | Cualquiera | Por código → fecha y estado. Por CUIT → fecha y estado del turno activo, o «sin turno activo» (igual si el CUIT no tiene cuenta). Máximo 10 por minuto por IP. `POST /api/consulta` | 6 ✔ |
| Crear primer admin | Sistema | Al arrancar, si no hay admin, se crea con email y contraseña de configuración (`Services/SemillaAdmin.cs`). | 5 ✔ |

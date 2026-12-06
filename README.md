# EnvíaYa · Gestión y rastreo de envíos

[![CI](https://github.com/mauroalberto080405-create/enviaya/actions/workflows/ci.yml/badge.svg)](https://github.com/mauroalberto080405-create/enviaya/actions/workflows/ci.yml)

**ES** · Sistema web interno para una empresa de courier **ficticia** de Lima: registra envíos, calcula su costo, los asigna a repartidores, guarda cada cambio de estado y permite que el cliente rastree su paquete con un código.
**EN** · Internal web system for a **fictional** Lima courier company: register shipments, price them, assign couriers, audit every status change, and let customers track packages by code.

> 🚧 **Estado / Status:** en construcción. Hecho: modelo de datos, reglas de negocio, sitio público, rastreo (web + API JSON), login de empleados y gestión de envíos. Siguiente: recuperación de contraseña, captcha y dashboard.
> Work in progress. Done: data model, business rules, public site, tracking (web + JSON API), staff login and shipment management. Next: password reset, captcha and dashboard.

## Stack

| Capa | Tecnología |
|---|---|
| Web | ASP.NET Core MVC (.NET 10 LTS), Razor, Bootstrap 5, JavaScript (`fetch`) |
| Datos | Entity Framework Core 10 (Code First + migraciones), SQL Server |
| Seguridad | ASP.NET Core Identity (roles Admin, Operador, Repartidor) |
| Pruebas | xUnit + SQLite en memoria + `WebApplicationFactory` · GitHub Actions |

## Arquitectura

```
src/
  EnviaYa.Core/            Entidades, enums, reglas de negocio puras e interfaces de servicios
  EnviaYa.Infrastructure/  DbContext, migraciones, servicios con acceso a datos, seed
  EnviaYa.Web/             Controladores MVC, vistas Razor, Program.cs
tests/
  EnviaYa.Tests/           Reglas (puras), servicios (SQLite en memoria) e integración HTTP
```

- **Core no depende de nada de infraestructura**: el cálculo de costo, la máquina de estados y el formato del código se prueban sin base de datos ni web.
- Los servicios devuelven `Resultado` en lugar de lanzar excepciones para errores esperados.
- **Autorización por recurso** en el servicio: un repartidor solo ve y modifica sus envíos (validado en el servidor, no solo ocultando botones).

### Reglas de negocio

- **Costo** = precio base de la zona y servicio + precio por cada kilo *iniciado* sobre el primero (1.2 kg → se cobran 2 kg). Siempre en el servidor, con `decimal`.
- **Fecha estimada**: días hábiles de lunes a sábado (sin domingos).
- **Código** `EY-AAAA-NNNNNN`, correlativo por año, con índice único.
- **Estados**: `Registrado → Recogido → EnTransito → EnReparto → Entregado`, más `Incidencia` y `Devuelto`. No se saltan pasos ni se retrocede; `EnReparto` exige repartidor asignado; `Entregado` exige *recibido por*; cada cambio crea un evento auditable.
- **Anular** es borrado lógico, solo Admin y solo si no fue entregado.

### Rastreo público

- `GET /rastreo/{codigo}`: página con progreso y línea de tiempo. Funciona **sin JavaScript** (el formulario hace `GET` y redirige a la URL limpia).
- `GET /api/rastreo/{codigo}`: JSON con fechas en UTC; `404` como `application/problem+json`. La portada lo consume con `fetch` para mostrar el resultado sin recargar.
- Solo expone estado, distrito, servicio y eventos: **nunca** nombres, teléfonos ni dirección.
- Límite de 30 consultas por minuto por IP (`429`), cabeceras de seguridad y páginas de error propias.
- Tema claro/oscuro y diseño adaptado a móvil.

### Gestión de envíos (Admin y Operador)

- `/Envios`: lista con búsqueda (código, nombre o teléfono), filtros por estado, zona, repartidor y fechas, paginación y **exportación a CSV** con los mismos filtros. Los filtros viajan en la URL, así que una búsqueda se puede guardar o compartir.
- `/Envios/Crear` y `/Envios/Editar/{id}`: formulario con validación en cliente y servidor (DataAnnotations) y **costo en vivo** con `fetch` a `GET /api/tarifas/calcular` (debounce y `AbortController`). El costo definitivo siempre lo recalcula el servidor.
- `/Envios/Detalle/{id}`: datos completos, línea de tiempo con quién hizo cada cambio, cambio de estado, asignación de repartidor y anulación (solo Admin, con confirmación).
- Login con ASP.NET Core Identity, bloqueo tras 5 intentos, protección contra *open redirect* y token anti-CSRF obligatorio en todos los `POST` (filtro global).

## Cómo ejecutarlo / Run locally

Requisitos: .NET SDK 10 y SQL Server (LocalDB, Express o Developer).

```bash
git clone https://github.com/mauroalberto080405-create/enviaya.git
cd enviaya
dotnet tool restore

# Solo si tu SQL Server no es (localdb)\MSSQLLocalDB:
dotnet user-secrets set "ConnectionStrings:EnviaYa" "Server=TU_SERVIDOR;Database=EnviaYa;Trusted_Connection=True;TrustServerCertificate=True" --project src/EnviaYa.Web

dotnet run --project src/EnviaYa.Web   # aplica migraciones y carga la demo
dotnet test
```

En entorno *Development* se cargan datos de demostración: 15 distritos, 10 tarifas y 40 envíos ficticios con historial.

### Usuarios de demo (solo para pruebas locales)

| Rol | Email | Contraseña |
|---|---|---|
| Admin | admin@enviaya.example | `Demo#2026` |
| Operador | operador@enviaya.example | `Demo#2026` |
| Repartidor | repartidor@enviaya.example | `Demo#2026` |
| Repartidor | repartidor2@enviaya.example | `Demo#2026` |

Los correos usan el dominio reservado `.example`; no corresponden a personas reales.

## Limitaciones conocidas / Known limitations

- Aún faltan: recuperación de contraseña, captcha, vista móvil del repartidor y dashboard (fases siguientes). Por ahora un repartidor que inicia sesión vuelve a la portada.
- Si se desactiva a un empleado con la sesión abierta, su cookie sigue siendo válida hasta la siguiente validación del *security stamp* (30 min por defecto).
- Sin control de concurrencia optimista: si dos operadores editan el mismo envío a la vez, gana el último en guardar.
- Datos y empresa 100 % ficticios.

## Desarrollo asistido por IA / AI-assisted development

Este proyecto se desarrolla con **Claude Code** (Anthropic) como asistente de programación. Los commits en los que participó lo indican con `Co-Authored-By`.
This project is built with **Claude Code** as a pair-programming assistant; assisted commits are marked with `Co-Authored-By`.

## Autor

**Mauro Contreras** · Ingeniería de Sistemas Computacionales (UPN) · [GitHub](https://github.com/mauroalberto080405-create)

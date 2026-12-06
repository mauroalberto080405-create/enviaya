# EnvíaYa · Gestión y rastreo de envíos

[![CI](https://github.com/mauroalberto080405-create/enviaya/actions/workflows/ci.yml/badge.svg)](https://github.com/mauroalberto080405-create/enviaya/actions/workflows/ci.yml)

**ES** · Sistema web interno para una empresa de courier **ficticia** de Lima: registra envíos, calcula su costo, los asigna a repartidores, guarda cada cambio de estado y permite que el cliente rastree su paquete con un código.
**EN** · Internal web system for a **fictional** Lima courier company: register shipments, price them, assign couriers, audit every status change, and let customers track packages by code.

> 🚧 **Estado / Status:** en construcción. Hecho: modelo de datos, reglas de negocio, sitio público, rastreo (web + API JSON), login de empleados, gestión de envíos, recuperación de contraseña por correo, captcha, vista móvil del repartidor, dashboard, guía en PDF con QR y avisos por correo al destinatario. Siguiente: capturas, video y despliegue.
> Work in progress. Done: data model, business rules, public site, tracking (web + JSON API), staff login, shipment management, email password reset, captcha, mobile courier view, dashboard, PDF shipping label with QR and status emails. Next: screenshots, video and deployment.

## Stack

| Capa | Tecnología |
|---|---|
| Web | ASP.NET Core MVC (.NET 10 LTS), Razor, Bootstrap 5, JavaScript (`fetch`) |
| Datos | Entity Framework Core 10 (Code First + migraciones), SQL Server |
| Seguridad | ASP.NET Core Identity (roles Admin, Operador, Repartidor), Cloudflare Turnstile |
| Correo | MailKit (SMTP, p. ej. Gmail) con cola en segundo plano (`BackgroundService` + `Channel`) |
| Documentos | QuestPDF (guía en PDF, licencia Community) y QRCoder (QR en SVG) |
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

### Guía en PDF y avisos al destinatario

- En el detalle de cada envío hay un **código QR** que abre el rastreo público y el botón **Imprimir guía (PDF)**: una etiqueta de 10 × 15 cm (el formato de las impresoras térmicas de courier) generada con **QuestPDF**, con el destinatario en grande, código, QR, peso, servicio y costo. Si el envío está anulado, la guía lo dice en rojo.
- El QR se genera con **QRCoder** como **SVG**: es vectorial (se imprime nítido) y no depende de `System.Drawing`, que no funciona en Linux.
- La guía se sirve con `Content-Disposition: inline` (se abre en el visor del navegador para imprimir) y `Cache-Control: no-store`, porque trae datos personales.
- Si el destinatario dejó su correo, recibe un aviso cuando su envío **sale a reparto** y cuando se **entrega** (con el nombre de quien lo recibió). El aviso sale de la misma cola de correos, **después** de guardar el cambio, así que nunca avisa de algo que no quedó registrado; y si el aviso falla, el cambio de estado no se cae.
- Los enlaces de los correos y del QR usan `App:UrlPublica` cuando está configurada, no la cabecera `Host` de la petición.

### Dashboard (Admin y Operador)

- `/Panel` es la pantalla de inicio de los gestores: cuatro cifras del día (registrados hoy contra ayer, en reparto, entregados hoy e incidencias abiertas), cada una enlazada a la lista de envíos ya filtrada.
- Gráficos con **Chart.js** (versión fija desde CDN con *Subresource Integrity*): envíos registrados y entregados por día (7, 14 o 30 días), envíos por estado y por zona. Debajo, la carga de trabajo de cada repartidor activo.
- Los conteos se hacen en SQL (`COUNT` / `GROUP BY`). La agrupación por día se hace en memoria porque el "día" es el de **Lima** y la base guarda UTC: un envío de las 23:00 cuenta para ese día y no para el siguiente.
- Accesibilidad: cada gráfico tiene su **tabla de datos** desplegable, las series se nombran con leyenda y etiqueta al final de la línea (no solo con color), paleta validada para daltonismo en modo claro y oscuro, y sin animaciones si el sistema pide movimiento reducido.

### Vista del repartidor (móvil)

- `/MisEntregas` es la pantalla de inicio del repartidor: sus envíos en reparto, pendientes y entregados hoy, con botones grandes para **llamar** al destinatario y abrir la dirección en el **mapa**.
- Puede salir a reparto, marcar **Entregado** (pide el nombre de quien recibe) o reportar una **Incidencia** con un motivo de lista y un detalle opcional. Los formularios usan `<details>`, así que funcionan sin JavaScript.
- Solo ve y modifica **sus** envíos: si envía a mano el id de otro, recibe 404 (no se revela que existe).

### Cuentas y seguridad

- **Olvidé mi contraseña**: se envía por correo un enlace con un token de Identity que vence en **1 hora** y sirve **una sola vez** (al cambiar la contraseña cambia el *security stamp*). La respuesta es siempre la misma, exista o no la cuenta, y el correo se encola en vez de enviarse durante la petición, así que tampoco se puede averiguar midiendo tiempos.
- Restablecer la contraseña también desbloquea la cuenta; cualquier cambio envía un **correo de aviso** al titular y cierra las otras sesiones abiertas en un máximo de 5 minutos.
- **Cambiar contraseña** desde el menú de usuario (pide la actual).
- **Captcha Cloudflare Turnstile** verificado en el servidor (si Cloudflare no responde, no deja pasar) en el login y en "olvidé mi contraseña".
- Límite de 20 peticiones por minuto por IP en login y contraseñas; mensajes de Identity traducidos al español.
- Si se configura `App:UrlPublica`, el enlace del correo usa esa URL y no la cabecera `Host`, para evitar el ataque *host header poisoning*.

> **Decisión:** el traspaso pedía captcha también en el rastreo público. No lo puse ahí: el rastreo ya tiene límite por IP, no muestra datos personales y los enlaces directos (desde un correo o un QR) deben abrirse sin fricción. El captcha queda donde protege algo: credenciales y envío de correos.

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

### Correo y captcha

Por defecto (`Correo:Modo = Carpeta`) los correos **no se envían**: se guardan como `.eml` en `src/EnviaYa.Web/App_Data/correos/` (ignorada por git). En *Development* el captcha usa las claves de prueba públicas de Cloudflare, que siempre aprueban.

Para enviar de verdad con Gmail (crea antes una **contraseña de aplicación** en tu cuenta de Google → Seguridad → Verificación en 2 pasos → Contraseñas de aplicaciones):

```bash
dotnet user-secrets set "Correo:Modo" "Smtp" --project src/EnviaYa.Web
dotnet user-secrets set "Correo:Remitente" "tu-cuenta@gmail.com" --project src/EnviaYa.Web
dotnet user-secrets set "Correo:Smtp:Usuario" "tu-cuenta@gmail.com" --project src/EnviaYa.Web
dotnet user-secrets set "Correo:Smtp:Contrasena" "la-contrasena-de-aplicacion" --project src/EnviaYa.Web
```

Para Turnstile real, crea un widget en el panel de Cloudflare y guarda `Turnstile:SiteKey` y `Turnstile:SecretKey` igual, con `Turnstile:Habilitado = true`. Las claves secretas **nunca** van en `appsettings.json`; si falta alguna, la app no arranca y dice cuál.

### Usuarios de demo (solo para pruebas locales)

| Rol | Email | Contraseña |
|---|---|---|
| Admin | admin@enviaya.example | `Demo#2026` |
| Operador | operador@enviaya.example | `Demo#2026` |
| Repartidor | repartidor@enviaya.example | `Demo#2026` |
| Repartidor | repartidor2@enviaya.example | `Demo#2026` |

Los correos usan el dominio reservado `.example`; no corresponden a personas reales.

## Limitaciones conocidas / Known limitations

- Para que el QR y los correos apunten al dominio real hay que configurar `App:UrlPublica` al desplegar; sin ella se usa la URL de la petición (útil en local).
- El destinatario no puede darse de baja de los avisos por correo (en un sistema real haría falta).
- El dashboard no se actualiza solo: muestra el estado al cargar la página. Los gráficos necesitan acceso al CDN de jsDelivr; si no carga, las cifras y las tablas de datos siguen disponibles.
- La vista del repartidor no funciona sin conexión (no es una PWA) y no guarda foto ni firma de la entrega, solo el nombre de quien recibe.
- Si se desactiva a un empleado con la sesión abierta, su cookie sigue siendo válida hasta la siguiente validación del *security stamp* (5 min).
- La cola de correos vive en memoria: si la app se reinicia, se pierden los correos aún no enviados (en producción iría en una tabla o un servicio de colas).
- Sin control de concurrencia optimista: si dos operadores editan el mismo envío a la vez, gana el último en guardar.
- Datos y empresa 100 % ficticios.

## Desarrollo asistido por IA / AI-assisted development

Este proyecto se desarrolla con **Claude Code** (Anthropic) como asistente de programación. Los commits en los que participó lo indican con `Co-Authored-By`.
This project is built with **Claude Code** as a pair-programming assistant; assisted commits are marked with `Co-Authored-By`.

## Autor

**Mauro Contreras** · Ingeniería de Sistemas Computacionales (UPN) · [GitHub](https://github.com/mauroalberto080405-create)

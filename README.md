# EnvíaYa · Gestión y rastreo de envíos

[![CI](https://github.com/mauroalberto080405-create/enviaya/actions/workflows/ci.yml/badge.svg)](https://github.com/mauroalberto080405-create/enviaya/actions/workflows/ci.yml)

**ES** · Sistema web interno para una empresa de courier **ficticia** de Lima: registra envíos, calcula su costo, los asigna a repartidores, guarda cada cambio de estado y permite que el cliente rastree su paquete con un código.
**EN** · Internal web system for a **fictional** Lima courier company: register shipments, price them, assign couriers, audit every status change, and let customers track packages by code.

> ✅ **Estado / Status:** funcional y probado (163 pruebas automatizadas + prueba del contenedor en CI). Rastreo público (web + API JSON), gestión de envíos con costo en vivo, vista móvil del repartidor, dashboard, guía en PDF con QR, avisos por correo, recuperación de contraseña, captcha y Docker.
> Working and tested (163 automated tests + container smoke test in CI): public tracking (web + JSON API), shipment management with live pricing, mobile courier view, dashboard, PDF label with QR, status emails, password reset, captcha and Docker.

### 🌐 Demo en vivo / Live demo: **[enviaya.runasp.net](https://enviaya.runasp.net)**

Prueba el rastreo público con el código **`EY-2026-000001`** (o cualquiera hasta `EY-2026-000040`). Se despliega solo desde GitHub Actions en cada cambio que pasa el CI.
Try public tracking with code **`EY-2026-000001`**. Auto-deployed by GitHub Actions on every change that passes CI.

**Cuentas demo / Demo accounts** (contraseña / password: `M8ur0CS4_05`) → [Acceso empleados](https://enviaya.runasp.net/Cuenta/Login)

| Rol | Email | Qué puede ver |
|---|---|---|
| Operador | `operador@enviaya.example` | Dashboard, envíos, crear y editar, guía PDF con QR |
| Repartidor | `repartidor@enviaya.example` | Vista móvil "Mis entregas" (mejor desde el celular) |
| Admin | `admin@enviaya.example` | Todo, incluido anular envíos |

Son cuentas **compartidas** con datos ficticios: cualquiera puede modificar los envíos, pero nadie puede cambiar su contraseña ni pedir un enlace de restablecimiento.
Shared accounts with fictional data; passwords cannot be changed or reset.

## Capturas / Screenshots

| | |
|---|---|
| ![Portada con rastreo](docs/capturas/01-portada.png) **Portada** con rastreo por código | ![Rastreo público](docs/capturas/02-rastreo.png) **Rastreo público**: progreso y línea de tiempo, sin datos personales |
| ![Dashboard](docs/capturas/03-panel.png) **Dashboard** del operador | ![Dashboard en modo oscuro](docs/capturas/06-panel-oscuro.png) **Modo oscuro** |
| ![Lista de envíos](docs/capturas/04-envios.png) **Envíos**: búsqueda, filtros y CSV | ![Detalle con QR](docs/capturas/05-detalle-qr.png) **Detalle**: historial, QR y guía en PDF |
| ![Vista móvil del repartidor](docs/capturas/07-mis-entregas-movil.png) **Repartidor** en el celular | ![Guía en PDF](docs/capturas/08-guia-pdf.png) **Guía** de 10 × 15 cm ([PDF de ejemplo](docs/guia-ejemplo.pdf)) |

Todas las capturas usan los datos ficticios de la demo. / All screenshots show fictional demo data.

## Stack

| Capa | Tecnología |
|---|---|
| Web | ASP.NET Core MVC (.NET 10 LTS), Razor, Bootstrap 5, JavaScript (`fetch`) |
| Datos | Entity Framework Core 10 (Code First + migraciones), SQL Server |
| Seguridad | ASP.NET Core Identity (roles Admin, Operador, Repartidor), Cloudflare Turnstile |
| Correo | MailKit (SMTP, p. ej. Gmail) con cola en segundo plano (`BackgroundService` + `Channel`) |
| Documentos | QuestPDF (guía en PDF, licencia Community) y QRCoder (QR en SVG) |
| Pruebas | xUnit + SQLite en memoria + `WebApplicationFactory` · GitHub Actions |
| Despliegue | Docker (imagen multi-etapa, usuario sin privilegios) + Docker Compose con SQL Server · GitHub Actions → MonsterASP.NET con Web Deploy · health check en `/salud` |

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
- Las claves de **Data Protection** (las que cifran la cookie de sesión y los tokens) se guardan en la base de datos: sobreviven a reinicios y a contenedores nuevos, así que desplegar no cierra la sesión de todos.
- Con `DatosDemo:BloquearContrasenas = true` (activado en Docker), las cuentas de demo compartidas **no** pueden cambiar su contraseña ni pedir un enlace de restablecimiento: un visitante no puede dejar a los demás sin acceso.
- Con `App:DetrasDeProxy = true` la app confía en `X-Forwarded-For` / `X-Forwarded-Proto` (necesario detrás de un balanceador que termina HTTPS, como Azure App Service en Linux); apagado por defecto para que nadie falsee su IP y evada el límite de peticiones.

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

### Con Docker (sin instalar .NET ni SQL Server)

```bash
cp .env.example .env        # y cambia las contraseñas de ese archivo
docker compose up --build
```

Abre http://localhost:8080 (estado: http://localhost:8080/salud). Levanta SQL Server 2022 Express y la app en modo *Production* con los datos de demo; los secretos salen de `.env`, que está en `.gitignore`. El mismo `docker compose` se ejecuta en CI: espera a `/salud`, inicia sesión y descarga una guía en PDF para comprobar que todo funciona dentro del contenedor.

## Despliegue / Deployment

La app necesita un hosting con .NET 10 (o Docker) y una base SQL Server. Al arrancar aplica las migraciones sola. Configuración (como variables de entorno o en un `appsettings.Production.json` que solo existe en el servidor, **nunca** en el repositorio):

| Variable | Para qué |
|---|---|
| `ConnectionStrings__EnviaYa` | Cadena de conexión a SQL Server |
| `App__UrlPublica` | URL pública, p. ej. `https://enviaya.tu-dominio` (QR y enlaces de los correos) |
| `App__DetrasDeProxy` | `true` si un proxy termina HTTPS delante de la app (Azure App Service Linux, contenedores) |
| `DatosDemo__Habilitar`, `DatosDemo__Contrasena`, `DatosDemo__BloquearContrasenas` | Cargar la demo y proteger sus cuentas |
| `Turnstile__Habilitado`, `Turnstile__SiteKey`, `Turnstile__SecretKey` | Captcha real de Cloudflare |
| `Correo__Modo`, `Correo__Remitente`, `Correo__Smtp__Usuario`, `Correo__Smtp__Contrasena` | Envío real de correos |

### MonsterASP.NET (gratis, IIS + SQL Server), desplegado desde GitHub

El workflow [`desplegar.yml`](.github/workflows/desplegar.yml) publica en MonsterASP **cada `push` a `main` que pasa el CI**:

1. compila para Windows de **32 bits** (`win-x86`): el plan gratis corre la app en un proceso IIS x86, y publicar solo para esa plataforma deja 51 MB en vez de 186 MB;
2. arma `appsettings.Production.json` con los **secretos de GitHub** (nunca se guarda en el repositorio);
3. sube la app con **Web Deploy**, con una página de mantenimiento mientras copia los archivos;
4. comprueba que `/salud` responda `Healthy`; si no, el despliegue queda en rojo.

Mientras no se configuren la cuenta y los secretos, el workflow no hace nada. Paso a paso, y cómo hacerlo a mano sin GitHub: [docs/monsterasp/README.md](docs/monsterasp/README.md).

IIS entrega el esquema y la IP reales a la app, así que aquí **no** hace falta `App:DetrasDeProxy`. Sin `Correo:Modo = Smtp` los correos se guardan como archivos en `App_Data` en lugar de enviarse.

Alternativa: **Azure App Service** con Azure SQL (también tiene planes gratuitos con límites; en Linux sí necesita `App__DetrasDeProxy=true`).

## Limitaciones conocidas / Known limitations

- La demo en línea corre en el **plan gratuito** de MonsterASP (256 MB de RAM, servidor en Europa, sin respaldos automáticos): puede tardar unos segundos en la primera visita tras un rato sin uso. Los visitantes comparten las cuentas de demo y pueden modificar los envíos ficticios (no las contraseñas). Como el login bloquea una cuenta 15 minutos tras 5 intentos fallidos, alguien podría bloquear a propósito una cuenta demo durante ese tiempo; las otras siguen disponibles.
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

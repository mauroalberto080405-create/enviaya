# Publicar EnvíaYa en MonsterASP.NET desde GitHub

Cada `push` a `main` que pasa el CI se publica solo en MonsterASP con el workflow [`desplegar.yml`](../../.github/workflows/desplegar.yml). Hasta que completes estos pasos, el workflow no hace nada.

## 1. En MonsterASP (admin.monsterasp.net)

1. Crea una cuenta en el plan **gratis**. No pide tarjeta: si en algún momento te la piden, no la pongas.
2. **Websites → crear sitio**: elige el subdominio, por ejemplo `enviaya.runasp.net`.
3. **Databases → crear base** tipo **SQL Server**. Copia la **cadena de conexión** que te muestra.
4. Entra al sitio → **Deploy** → tarjeta *Visual Studio access* → activa **WebDeploy**. Anota los 4 datos que aparecen: *Server*, *Site*, *Login* y *Password*.

## 2. En GitHub (tu repositorio → Settings → Secrets and variables → Actions)

En la pestaña **Secrets** (*New repository secret*):

| Nombre | Valor |
|---|---|
| `MONSTERASP_SERVIDOR` | El *Server* de WebDeploy, p. ej. `https://site1234.siteasp.net:8172` |
| `MONSTERASP_SITIO` | El *Site*, p. ej. `site1234` |
| `MONSTERASP_USUARIO` | El *Login* |
| `MONSTERASP_CONTRASENA` | El *Password* de WebDeploy |
| `BD_CADENA_CONEXION` | La cadena de conexión de la base |
| `DEMO_CONTRASENA` | Una contraseña nueva para las cuentas demo del sitio público (la compartirás en tu CV: no reutilices una tuya) |

En la pestaña **Variables** (*New repository variable*):

| Nombre | Valor |
|---|---|
| `URL_PUBLICA` | La dirección de tu sitio, p. ej. `https://enviaya.runasp.net` |
| `DESPLEGAR_MONSTERASP` | `true` |

Opcional: `TURNSTILE_SITE_KEY` y `TURNSTILE_SECRET_KEY` (secretos) para activar el captcha real de Cloudflare con tu dominio.

## 3. Primer despliegue

Pestaña **Actions → Desplegar a MonsterASP → Run workflow**. El workflow:

1. publica la app para Windows de 32 bits (el plan gratis corre en un proceso IIS x86);
2. arma `appsettings.Production.json` con los secretos (nunca se guarda en el repositorio);
3. la sube con Web Deploy (con página de mantenimiento mientras copia los archivos);
4. espera a que `https://tu-sitio/salud` responda `Healthy`. La primera vez crea las tablas y carga los datos ficticios.

Desde ahí, cada `push` a `main` con el CI en verde se despliega solo.

## Si algo falla

- **Error 404 o de conexión en "Desplegar"**: revisa `MONSTERASP_SERVIDOR` y `MONSTERASP_SITIO` (el workflow acepta el servidor con o sin `https://`, puerto o `/msdeploy.axd`).
- **401 / no autorizado**: la contraseña de WebDeploy cambió; actualiza `MONSTERASP_CONTRASENA`.
- **"/salud" no responde Healthy**: casi siempre es la cadena de conexión. En el panel de MonsterASP puedes ver los registros del sitio.

## Despliegue manual (sin GitHub)

Si prefieres hacerlo a mano: `dotnet publish src/EnviaYa.Web -c Release -r win-x86 --self-contained false -o publicar`, copia [`appsettings.Production.ejemplo.json`](appsettings.Production.ejemplo.json) como `publicar/appsettings.Production.json`, rellénalo y sube `publicar/` con el perfil de Web Deploy del panel (Visual Studio → Publicar → Importar perfil) o por FTP.

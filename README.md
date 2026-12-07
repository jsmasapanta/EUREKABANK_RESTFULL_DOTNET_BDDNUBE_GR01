# EurekaBank — RESTful .NET con base de datos en la nube (AWS RDS · SQL Server)

**EUREKABANK_RESTFUL_DOTNET_BDDNUBE_GR01** · ESPE · Arquitectura de Software · NRC 36884 · Grupo 1 · Tutor: Ing. Mauricio Campaña
Repositorio: https://github.com/jsmasapanta/EUREKABANK_RESTFULL_DOTNET_BDDNUBE_GR01

Proyecto de **Arquitectura de Software (ESPE)**: un **API REST** en .NET (ASP.NET Web API 2, JSON) que maneja las cuentas de ahorro de **EurekaBank** sobre **SQL Server en la nube de AWS (Amazon RDS)**, y **cuatro clientes** que lo consumen: **consola, escritorio, web y móvil**.

Es la evolución del TG.1.4 (base de datos local): el modelo, los scripts y los clientes son los mismos; cambia **dónde vive la base** (Amazon RDS for SQL Server) y, por eso, la cadena de conexión del servidor. El banco trabaja **solo en dólares**.

Operaciones: **consultar cuenta y movimientos, depósito, retiro y transferencia**. Cada operación queda grabada en la tabla `Movimiento` y actualiza el saldo de `Cuenta` dentro de una transacción.

| | |
|---|---|
| **Usuario de la app** | `monster` / `monster69` (tabla `Empleado`, código `0012`) |
| **Login de SQL Server** | `monster` / `monster` (lo usa el servidor para conectarse) |
| **Base de datos** | `EUREKABANK_REST` en **Amazon RDS for SQL Server 2019 Express** (región `us-east-1`, instancia `eurekabank`, `db.t3.micro`, capa gratuita). En la misma instancia está `EUREKABANK`, de la versión SOAP |
| **Endpoint de la BDD** | `eurekabank.c2pmqkss600p.us-east-1.rds.amazonaws.com,1433` (solo acepta la IP pública del servidor, grupo de seguridad `eurekabank-sg`) |
| **Panel del servidor** | `http://IP-DE-LA-PC:8088/` en IIS (login, estado, sesiones, peticiones por cliente y prueba rápida) |
| **API REST** | `http://IP-DE-LA-PC:8088/api/eurekabank/...` en IIS (sitio `EUREKA_REST`) · por defecto `192.168.100.2` |
| **Cliente web** | `http://IP-DE-LA-PC:5088` en IIS (sitio `EUREKA_REST_WEB`, se publica con `04. CLIWEB\publicar_web_iis.ps1` como administrador) |
| **IDE** | Visual Studio 2022 Community |
| **Paquetes** | `ec.edu.monster.db` · `modelo` · `servicio` · `ws` (servidor) y `modelo` · `vista` · `controlador` · `servicio` (clientes) |
| **Sesión** | Token de 30 minutos en el header `Authorization: Bearer <token>`; `POST logout` lo invalida |
| **Patrones** | Singleton (`ConexionBD`, `EurekaServicio`, `GestorSesiones`, `MonitorServidor`, `ClienteEureka`, `ClienteRest`) · MVC en los clientes |

Los puertos (8088 / 5088) son distintos a los del TG.1.2 SOAP (8087 / 5087): los dos proyectos pueden estar publicados a la vez.

---

## Inicio de sesión en cada cliente

Todos piden `monster` / `monster69`, muestran los intentos restantes que envía el servidor y si el servidor responde, y permiten cambiar la IP y el puerto del servidor desde la misma pantalla.

| Panel del servidor (`http://IP:8088/`) | Cliente web (`http://IP:5088/`) |
|:-:|:-:|
| <img src="05.%20DOCUMENTACI%C3%93N/capturas/SERVIDOR/01_panel_login.png" width="420"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIWEB/01_login_intentos.png" width="420"> |
| **Escritorio (Windows Forms)** | **Consola** |
| <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIESC/01_login_intentos.png" width="420"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLICON/03_login_error.png" width="420"> |
| **Móvil (tablet Samsung SM-P610)** | **Móvil: intentos restantes** |
| <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIMOV/01_login.png" width="420"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIMOV/03_login_intentos.png" width="420"> |

---

## Mashup: pagos y cobros QR, agencias con rutas y divisas

Ampliación del taller de **Mashups** del Ing. Campaña (adaptado de Java/MySQL a .NET/SQL Server en AWS). **Consola y escritorio** solo llevan la base a la nube; los mashups están en **web y móvil**.

| Módulo | Qué hace | Servicios externos |
|---|---|---|
| **Pagar con QR** | Leer el QR del comercio, ver sus datos, pagar con la clave de 6 dígitos de la cuenta, comprobante e historial | QRCoder (genera el PNG en el servidor) · html5-qrcode (web) · ZXing.Net.Maui (cámara de la tablet) |
| **Agencias** | Mapa con las agencias, ubicación del cliente (GPS o toque en el mapa), **comparación de todas las agencias por tiempo en auto** (OSRM Table API) y la más conveniente, rutas alternativas con la **mejor ruta** e indicaciones | Leaflet + OpenStreetMap · Geolocation API / GPS de la tablet · OSRM (Route y Table) |
| **Cobrar con QR** (taller .NET) | El comercio genera un cobro con **importe fijo** que **vence en 10 minutos** y se paga **una sola vez**; estados PENDIENTE → CONFIRMADO / EXPIRADO / CANCELADO | QRCoder · la pantalla consulta el estado cada 3 s |
| **Divisas** (taller .NET) | Convierte una cantidad en dólares a la moneda elegida | API Frankfurter |
| **Conversión** | Saldo de la cuenta en EUR, COP, PEN, MXN, BRL, CLP, ARS, GBP, JPY o CNY (el banco sigue en dólares) | API Frankfurter (`api.frankfurter.dev`, sin clave) |

- **Base (`03. BDD/05_Mashup.sql`):** tablas `Agencia` (latitud/longitud), `Establecimiento` (comercio con su cuenta receptora), `CodigoQR` (token UUID) y `Pago` (con clave de idempotencia única); movimientos **011 Pago QR** y **012 Cobro QR**; 6 agencias y 3 comercios de ejemplo (datos ilustrativos).
- **Cobro QR (`SolicitudPagoQR`):** el QR es `EUREKABANK|COBRO|<uuid>`; el servidor cobra el **importe guardado** (aunque el cliente envíe otro), bloquea el cobro con `UPDLOCK` y un **índice único** en `Pago.int_solicodigo` impide dos pagos del mismo cobro. El pago queda `CONFIRMADO`, `RECHAZADO` o `CANCELADO`. Se mantiene ADO.NET (sin Entity Framework) y la autorización con la clave de la cuenta.
- **QR fijo del comercio:** contiene solo `EUREKABANK|PAY|<uuid>` — ni cuenta, ni saldo, ni claves. El pago lo autoriza la **clave de la cuenta** y el servidor debita y acredita en **una sola transacción**; reenviar el mismo pago **no cobra dos veces**.
- **API:** `GET agencias`, `GET comercios`, `GET qr?codigo=`, `GET qr/imagen?comercio=` (sin token: el QR va impreso), `POST pagoqr`, `GET pagos?cuenta=`, `GET conversion?cuenta=&moneda=`, `GET monedas`, `POST cobroqr`, `GET cobroqr?codigo=`, `POST cobroqr/cancelar`, `GET divisas?cantidad=&moneda=`; `GET qr/imagen?cobro=` da el PNG de un cobro. El panel tiene la pestaña **Comercios QR**.
- **Cámara y GPS en el navegador** solo funcionan con **https o localhost**: `publicar_web_iis.ps1` agrega `https://IP:5443` (certificado de prueba: aceptar el aviso la primera vez). Sin https, el QR se puede **subir como foto** o escribir, y la ubicación se marca tocando el mapa.

| Web: pago QR | Web: mejor ruta (OSRM) | Móvil: pago QR con la cámara |
|:-:|:-:|:-:|
| <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIWEB/13_pagoqr_comprobante.png" width="300"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIWEB/16_agencias_mejor_ruta.png" width="300"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIMOV/16_pagoqr_comprobante.png" width="170"> |

| Web: cobro QR confirmado | Web: agencias por tiempo (OSRM Table) | Web: divisas |
|:-:|:-:|:-:|
| <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIWEB/22_cobro_qr_confirmado.png" width="300"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIWEB/18_agencias_comparacion.png" width="300"> | <img src="05.%20DOCUMENTACI%C3%93N/capturas/CLIWEB/23_divisas.png" width="300"> |

---

## 1. Arquitectura

```
                 X-Cliente          ┌───────────────────────────────────────────────┐
  CLICON (consola)   CONSOLA ────►  │ IIS :8088 (sitio EUREKA_REST)                 │
  CLIESC (escritorio) ESCRITORIO ►  │  /                 panel (index.html) PANEL   │
  CLIWEB  :5088      WEB ────────►  │  /api/eurekabank/* Web API 2 · JSON           │      ┌────────────────────┐
  CLIMOV (Android)   MOVIL ──────►  │  ec.edu.monster.ws       EurekabankController │      │ AWS RDS (us-east-1)│
                                    │  ec.edu.monster.servicio EurekaServicio ───────────► │ SQL Server Express │
    HTTP + JSON + Authorization:    │    GestorSesiones · MonitorServidor           │ TLS │ EUREKABANK_REST    │
    Bearer <token>                  │  ec.edu.monster.db       ConexionBD           │:1433│ login monster      │
                                    └───────────────────────────────────────────────┘
```

- **Protocolo:** REST sobre HTTP con **JSON** (camelCase). GET para consultar y POST para el login y las operaciones.
- **Errores:** el servidor responde un **código HTTP** con `ErrorServicio { codigo, mensaje }`:

  | HTTP | `codigo` | Cuándo |
  |---|---|---|
  | 400 | `VALOR_INVALIDO` | Cuenta sin 8 dígitos, importe ≤ 0, con más de 2 decimales o que no es número, datos vacíos |
  | 401 | `CREDENCIALES_INVALIDAS` | Usuario o clave incorrectos (con los intentos restantes) |
  | 401 | `SESION_INVALIDA` | Sin token, token inventado, cerrado o vencido |
  | 423 | `USUARIO_BLOQUEADO` | Tercer intento fallido o usuario aún bloqueado |
  | 409 | `REGLA_NEGOCIO` | Cuenta inexistente o no activa, saldo insuficiente, misma cuenta |
  | 503 | `ERROR_BD` | Sin conexión con AWS RDS (internet o IP no permitida en el grupo de seguridad) |

  Cada cliente muestra el `mensaje` en rojo; si no llega al servidor dice *"No se pudo conectar a {url}. Verifica IP, puerto y red."*
- **Por qué Web API 2 en .NET Framework** (igual que el proyecto de referencia del otro grupo): se publica en IIS con el grupo **.NET CLR v4.0**, sin instalar el *Hosting Bundle* de ASP.NET Core.

## 2. Estructura del repositorio

```
01. UML/01. ERS         ERS_EUREKABANK_RESTFUL_DOTNET_BDD_GR01.docx
01. UML/02. ECUD        ECUD_EUREKABANK_RESTFUL_DOTNET_BDD_GR01.docx
01. UML/03. DIAGRAMAS   PowerDesigner 16.7 (.oom/.eam + .png): 01_CASO_USO, 02_ACTIVIDAD,
                        03_SECUENCIA, 04_CLASES, 05_ARQUITECTURA
02. MER/                modelo conceptual, lógico y físico (.puml + .png)
03. BDD/                01_Crea_BD.sql, 02_Carga_Datos.sql, 03_Crea_Login_monster.sql,
                        04_Consultas_Prueba.sql y crear_bdd.ps1 (ejecuta todo)
04. SERVIDOR/           EUREKA_RESTFUL_DOTNET_SERVIDOR (Web API 2 .NET Framework 4.7.2, panel index.html) + publicar_iis.ps1
04. CLICON/             EUREKA_RESTFUL_DOTNET_CLICON  (consola .NET Framework 4.7.2)
04. CLIESC/             EUREKA_RESTFUL_DOTNET_CLIESC  (Windows Forms .NET Framework 4.7.2)
04. CLIWEB/             EUREKA_RESTFUL_DOTNET_CLIWEB  (ASP.NET Core MVC .NET 8) + publicar_web_iis.ps1 y scripts de red local
                        (Iniciar-RedLocal.ps1, Detener-RedLocal.ps1, Habilitar-Firewall-RedLocal.ps1)
04. CLIMOV/             EUREKA_RESTFUL_DOTNET_CLIMOV  (.NET MAUI Android .NET 9, sucesor de Xamarin)
05. DOCUMENTACIÓN/      manual, presentación y capturas
Directory.Build.props   envía obj a %LOCALAPPDATA%\EUREKA_REST\obj (la ruta de la carpeta pasa de 260 caracteres)
```

## 3. Endpoints del API

Todas las rutas empiezan con `http://IP:8088/api/eurekabank/`.

| Verbo | Ruta | Cuerpo / parámetros | Token | Respuesta 200 | Qué hace en la BDD |
|---|---|---|:-:|---|---|
| POST | `login` | `{ usuario, clave }` | No | `{ codigo, usuario, nombre, token }` | Busca en `Empleado`; 3 intentos y bloqueo de 2 min |
| POST | `logout` | — | Bearer | `{ cerrada: true/false }` | Invalida el token (no toca la BDD) |
| GET | `estado` | — | No | `EstadoServidor` | Métricas del monitor; no cuenta como petición |
| GET | `cuenta` | `?numero=00100001` | Sí | `Cuenta` | `Cuenta` + `Cliente` + `Moneda` + `Sucursal` |
| GET | `movimientos` | `?cuenta=00100001` | Sí | lista de `Movimiento` | `Movimiento` + `TipoMovimiento`, el más reciente primero |
| POST | `deposito` | `{ cuenta, importe, codEmpleado }` | Sí | `{ cuenta, saldo }` | suma saldo, movimiento **003** |
| POST | `retiro` | `{ cuenta, importe, codEmpleado }` | Sí | `{ cuenta, saldo }` | valida saldo, resta, movimiento **004** |
| POST | `transferencia` | `{ cuentaOrigen, cuentaDestino, importe, codEmpleado }` | Sí | `{ cuenta, saldo }` del origen | **009** en el origen y **008** en el destino, cada uno con la otra cuenta como referencia |

**Reglas (todas en el servidor):** cuenta de 8 dígitos; importe numérico, mayor que cero, con máximo 2 decimales y hasta 1 000 000; la cuenta debe estar `ACTIVO`; el retiro y la transferencia exigen saldo suficiente; la transferencia es entre cuentas distintas (todas en dólares). Las cuentas se leen con `UPDLOCK` dentro de la transacción, así dos operaciones simultáneas sobre la misma cuenta no se pisan. El número de movimiento es `int_cuencontmov + 1`.

### Sesión con token (30 minutos)

`POST login` devuelve un **token** (32 caracteres hexadecimales). `cuenta`, `movimientos`, `deposito`, `retiro` y `transferencia` lo exigen en el header HTTP:

```http
Authorization: Bearer 9f3c…
X-Cliente: CONSOLA
```

Sin token, con uno inventado o vencido responden **401** `{ "codigo": "SESION_INVALIDA", "mensaje": "Token inválido o expirado. Inicie sesión." }`. `GestorSesiones` (Singleton) guarda `token → vencimiento`, renueva los 30 minutos en cada uso, borra los vencidos cada minuto y cuenta las sesiones activas. `POST logout` lo invalida. Ningún cliente muestra el token.

### Monitor y panel (`http://IP:8088/`)

`MonitorServidor` (Singleton, seguro entre hilos) guarda **en memoria** la hora de inicio, el total de peticiones y de operaciones exitosas, el conteo por cliente (`WEB`, `MOVIL`, `ESCRITORIO`, `CONSOLA`, `PANEL`, `OTRO`), el conteo por operación (`Deposito`, `Retiro`, `Transferencia`, `Consulta`, `Movimientos`) y los **últimos 60 eventos** (hora, cliente, operación, éxito). **No guarda claves, tokens ni montos** y se reinicia al volver a desplegar. El cliente se toma del header **`X-Cliente`** que envía cada aplicación.

La raíz del sitio abre el **panel** (`index.html` + `panel.js` + `panel.css` + `monster.jpg`). Primero pide **login** (`POST login` con un empleado de la BD, `monster` / `monster69`) y después muestra dos pestañas: **Servicio** (tabla de endpoints con método, ruta, parámetros y si piden token; enlaces al API, al estado y al cliente web; prueba rápida de consulta y depósito) y **Monitoreo** (estado *Servicio activo / Sin respuesta* cada 3 s con `GET estado`, tarjetas de tiempo activo, sesiones, operaciones y peticiones, eventos en tiempo real y barras por operación y por cliente). El panel envía `X-Cliente: PANEL`, guarda la sesión en `sessionStorage`, el botón **Cerrar sesión** llama a `POST logout` y los textos se escapan antes de mostrarse. CORS está habilitado (`Authorization`, `X-Cliente`) para probar el API desde otra página.

## 4. Patrones: Singleton y MVC

### Singleton (constructor privado + `Lazy<T>`, seguro entre hilos)

| Dónde | Clase | Uso |
|---|---|---|
| Servidor | `ec.edu.monster.db.ConexionBD` | Lee la cadena `EurekaBank` de `Web.config` una vez; `ConexionBD.Instancia.AbrirConexion()` |
| Servidor | `ec.edu.monster.servicio.EurekaServicio` | `EurekaServicio.Instancia.RegistrarRetiro(...)`; guarda los intentos de login |
| Servidor | `ec.edu.monster.servicio.GestorSesiones` | Tokens y vencimientos |
| Servidor | `ec.edu.monster.servicio.MonitorServidor` | Métricas del panel |
| CLICON / CLIESC | `ec.edu.monster.servicio.ClienteEureka` | `ClienteEureka.Instancia` (un solo `HttpClient`) |
| CLIWEB | `ec.edu.monster.servicio.ClienteEureka` | `builder.Services.AddSingleton<ClienteEureka>()` |
| CLIMOV | `ClienteRest` y `ControladorEureka` | `ClienteRest.Instancia`, `ControladorEureka.Instancia` |

### MVC en los clientes (`ec/edu/monster/...`)

| Cliente | modelo | vista | controlador |
|---|---|---|---|
| CLICON | `Empleado`, `Cuenta`, `Movimiento`, `ErrorServicio`, `Solicitudes`, `TipoOperacion` | `VistaConsola` | `ControladorConsola` |
| CLIESC | ídem | `FormBienvenida`, `FormLogin`, `FormPrincipal`, `PanelMovimientos`, `PanelOperacion`, `FormComprobante`, `TarjetaCuenta`, `GraficoCuenta`, `IndicadorServidor` | `ControladorEureka` |
| CLIWEB | ídem + `ViewModels.cs` | `vista/Acceso/Login`, `vista/Banco/Movimientos`, `vista/Banco/Operacion` | `AccesoController`, `BancoController` |
| CLIMOV | ídem | `BienvenidaPage`, `LoginPage`, `MenuPage`, `MovimientosPage`, `OperacionPage`, `ComprobantePage` | `ControladorEureka` |

**Los clientes solo presentan; todo viene del servidor:**
- **`modelo/`**: `Empleado`, `Cuenta`, `Movimiento`, `ErrorServicio` y los cuerpos `SolicitudLogin`, `SolicitudMovimiento`, `SolicitudTransferencia`, `ResultadoOperacion`, `ResultadoCierre` con **solo get/set** (lo que viaja en JSON).
- **`servicio/`**: `ClienteEureka` (`ClienteRest` en el móvil) arma la petición HTTP con `X-Cliente` y `Authorization: Bearer`, envía y lee el JSON y, si el código no es 2xx, lanza `ErrorServicioException` con el `mensaje` del servidor. `ConfiguracionServidor` arma la URL desde la IP y el puerto.
- **`controlador/`**: solo pasa las llamadas de la vista al servicio y guarda el empleado de la sesión.
- **`vista/`**: las pantallas, el formato (`Formato`: dinero, títulos, colores) y la imagen de **Monsters Inc.** (`monster.jpg`).

**Todo lo demás está en el servidor:** el login y los **3 intentos** (al tercero el usuario queda bloqueado 2 minutos), el formato de la cuenta, el importe, las cuentas distintas, el saldo y el estado. El cliente solo convierte el importe a número y muestra el mensaje del error.

## 5. Requisitos

| Herramienta | Para qué |
|---|---|
| Cuenta de **AWS** con la instancia RDS `eurekabank` (SQL Server Express) y la IP pública de la PC del servidor en el grupo de seguridad `eurekabank-sg` | Base `EUREKABANK_REST` |
| `sqlcmd` (o SQL Server Management Studio) | Ejecutar los scripts contra AWS |
| **Visual Studio 2022 Community** con *ASP.NET y web*, *Escritorio .NET* y *.NET MAUI* | Todo el código |
| IIS con ASP.NET 4.8 (API) y el **ASP.NET Core Hosting Bundle 8** (cliente web) | Publicar en red |
| Conexión a internet la primera vez | Visual Studio descarga los paquetes NuGet de Web API |
| Celular Android 7.0+ con depuración USB | Cliente móvil |

> **Regla de oro:** abre **cada solución en su propia ventana de Visual Studio**. Si abres otra solución en la ventana del servidor, se apaga IIS Express.

---

## Paso 0 — Base de datos (`03. BDD`)

La base vive en AWS: se crea una sola vez con el usuario maestro `admin` de RDS. El script **solo borra y crea `EUREKABANK_REST`**; la base `EUREKABANK` del proyecto SOAP no se toca. Si cambias de red, en AWS → `eurekabank-sg` → *Editar reglas de entrada* → Origen **Mi IP**.

**Opción A (script):** en PowerShell, dentro de `03. BDD` (la clave de `admin` no se escribe en ningún archivo):
```powershell
$env:SQLCMDPASSWORD = Read-Host 'Clave de admin'
powershell -ExecutionPolicy Bypass -File .\crear_bdd.ps1 -Usuario admin
```
**Opción B (SSMS):** abre y ejecuta en orden `01_Crea_BD.sql`, `02_Carga_Datos.sql`, `03_Crea_Login_monster.sql`.

**Cuentas de prueba:**

| Cuenta | Cliente | Moneda | Saldo inicial | Estado |
|---|---|---|---|---|
| 00100001 | Alan Aranda | Dólares | 6 900.00 | ACTIVO |
| 00100002 | Alan Aranda | Dólares | 4 500.00 | ACTIVO |
| 00200001 | Rosa Flores | Dólares | 7 000.00 | ACTIVO |
| 00200002 | Eric Coronel | Dólares | 6 800.00 | ACTIVO |
| 00200003 | Edgar Chávez | Dólares | 6 000.00 | ACTIVO |
| 00300001 | Gabriel Gonzales | Dólares | 0.00 | CANCELADO |

## Paso 1 — Servidor (`04. SERVIDOR`)

1. Abre `EUREKA_RESTFUL_DOTNET_SERVIDOR.sln`. La primera vez Visual Studio **restaura los paquetes NuGet** (Web API 5.2.9 y Newtonsoft.Json); `nuget.config` los guarda en `%LOCALAPPDATA%\EUREKA_REST_SERVIDOR\packages`.
2. **Depurar → Iniciar sin depurar**: abre el panel `http://localhost:8088/` (el API está en `/api/eurekabank/`).
3. La conexión está en `Web.config` (`Data Source=eurekabank.c2pmqkss600p.us-east-1.rds.amazonaws.com,1433;Initial Catalog=EUREKABANK_REST;User ID=monster;Password=monster;Encrypt=True;…`). Como RDS trabaja en UTC, la fecha de cada movimiento la pone el servidor (`DateTime.Now`, hora de Ecuador).

## Paso 2 — Consola (`04. CLICON`)

Abre `EUREKA_RESTFUL_DOTNET_CLICON.sln` en otra ventana → **Iniciar sin depurar** → `monster` / `monster69`. Menú: **[1] Consultar cuenta y movimientos, [2] Depósito, [3] Retiro, [4] Transferencia, [5] Estado del servidor, [0] Cerrar sesión** (llama a `logout`). El servidor se configura en el login con **S**, en `App.config` (`RestHost`, `RestPuerto` = 8088) o sin recompilar con las variables `REST_HOST` / `REST_PORT`:
```powershell
$env:REST_HOST = "192.168.100.2"; .\EUREKA_RESTFUL_DOTNET_CLICON.exe
```

## Paso 3 — Escritorio (`04. CLIESC`)

Abre `EUREKA_RESTFUL_DOTNET_CLIESC.sln` → **Iniciar sin depurar** → bienvenida y login. Menú lateral: **Movimientos, Depósito, Retiro, Transferencia**. Pide confirmación antes de registrar y muestra el comprobante. Servidor en la fila **Servidor [IP] : [puerto] → Cambiar** del login o en `App.config` (`RestHost`, `RestPuerto`).

**Sin abrir Visual Studio (otra PC del grupo):** doble clic en `04. CLIESC\Abrir_Cliente_Escritorio.bat`. Pregunta la IP de la PC del servidor (el puerto por defecto es 8088), comprueba que el API responda, compila el cliente la primera vez si aún no existe el `.exe` y lo abre apuntando a ese servidor. También desde cmd:
```bat
Abrir_Cliente_Escritorio.bat 10.40.65.203 8088
```

## Paso 4 — Web (`04. CLIWEB`)

Abre `EUREKA_RESTFUL_DOTNET_CLIWEB.sln` → **Iniciar sin depurar** → `http://localhost:5088`. Servidor en **⚙ Servidor · cambiar** del login o en `appsettings.json`, sección `ServidorRest` (`Host`, `Puerto` = 8088). Para publicarla en IIS: `publicar_web_iis.ps1` como administrador (sitio `EUREKA_REST_WEB`, puerto 5088, conserva `appsettings.json`). Incluye filtro `[RequiereSesion]` y `ValidateAntiForgeryToken`. Es *responsive* y tiene modo oscuro.

## Paso 5 — Móvil (`04. CLIMOV`)

Celular con **Depuración USB**, abrir `EUREKA_RESTFUL_DOTNET_CLIMOV.sln`, elegir el celular y **Iniciar sin depurar**. La app se instala como **EurekaBank REST** (`ec.edu.monster.eureka.rest`), sin reemplazar la del TG.1.2. En el login, cuadro **⚙ Servidor REST (IIS)**: IP y puerto → **Guardar** (**Restablecer** vuelve al valor de `appsettings.json`).

- Por WiFi (lo normal): IP de la PC con IIS, puerto 8088
- Por cable: `adb reverse tcp:8088 tcp:8088` y servidor `localhost`, puerto 8088
- Emulador: `10.0.2.2`, puerto 8088

Para instalar con adb sin Visual Studio: compilar con `-p:EmbedAssembliesIntoApk=true -t:SignAndroidPackage` (si no, la app se cierra al abrir) y borrar antes los APK viejos de `bin`.
`Directory.Build.props` manda `obj` a `%LOCALAPPDATA%\EUREKA_REST_CLIMOV\obj` (Android falla con rutas de más de 260 caracteres).

## Configuración del servidor en cada cliente

El servidor corre en **IIS** y los clientes lo buscan por la **IP de la PC** (no `localhost`): por defecto `192.168.100.2:8088`. Como la IP cambia según la red, **cada cliente la puede cambiar desde su propia pantalla** sin recompilar. En el campo de IP se acepta la IP sola, `IP:puerto` o la URL completa (`http://192.168.100.2:8088/api/eurekabank/`). Si la configuración es inválida el cliente **no se cierra**: muestra el error y deja corregirla.

| Cliente | Cambiar desde la pantalla | Valor por defecto | Envía `X-Cliente` |
|---|---|---|---|
| Consola | En el login escribir **S** → IP y puerto (se guardan en el `.exe.config`) | `App.config` → `RestHost`, `RestPuerto` (o variables `REST_HOST`, `REST_PORT`) | `CONSOLA` |
| Escritorio | Login → fila **Servidor** `[IP] : [puerto]` → **Cambiar** | `App.config` → `RestHost`, `RestPuerto` | `ESCRITORIO` |
| Web | Login → **⚙ Servidor · cambiar** → **Guardar** (se guarda en `appsettings.json`) | `appsettings.json` → `ServidorRest:Host`, `Puerto` | `WEB` |
| Móvil | Login → **⚙ Servidor REST (IIS)** → **Guardar** (queda en el teléfono; **Restablecer** vuelve al valor por defecto) | `appsettings.json` incrustado (`EmbeddedResource`) | `MOVIL` |

## Presentación de los clientes (estilo Monsters Inc.)

| Mejora | Consola | Escritorio | Web | Móvil |
|---|:-:|:-:|:-:|:-:|
| Título **MONSTER** y **EUREKA BANK** | letras de bloque | marca en el menú | marca en el menú | login y menú |
| Bienvenida con Sulley y Boo (`monster.jpg`) | — | `FormBienvenida` | login con foto | `BienvenidaPage` |
| Intentos de login con 3 caritas 👾 (según "Intentos restantes") | ■ ■ □ | ✔ | ✔ | ✔ |
| Indicador **Servidor activo / Sin respuesta** y minutos de sesión | encabezado + opción 5 | barra de estado | arriba a la derecha | login y menú |
| Cuenta como **tarjeta bancaria** (0010 0001, titular, saldo) | — | ✔ | ✔ | ✔ |
| **Gráficos**: total por tipo y evolución del saldo | — | ✔ | ✔ | ✔ |
| **Comprobante** con N.º de movimiento y sello APROBADO | marco doble | ventana + Imprimir | ventana + Imprimir/PDF | ventana + Compartir |
| "Enviando…" mientras responde el servidor | spinner ⠹ | cursor de espera | — | indicador |
| Modo oscuro | — | — | ✔ (se recuerda) | ✔ |

El número de movimiento y el titular del comprobante se piden con `GET cuenta` justo después de la operación.

## Paso 6 — Trabajo en red (IIS)

| Integrante | Rol |
|---|---|
| 1 | Base de datos + servidor + consola |
| 2 | Web + escritorio (apuntando a la IP del integrante 1) |
| 3 | Móvil en celular real (misma WiFi) |

IIS Express solo acepta conexiones locales. El integrante 1 compila el servidor, cierra su Visual Studio y ejecuta **como administrador**:
```powershell
powershell -ExecutionPolicy Bypass -File "RUTA\04. SERVIDOR\publicar_iis.ps1"
powershell -ExecutionPolicy Bypass -File "RUTA\04. CLIWEB\publicar_web_iis.ps1"
```
El primero crea el sitio **EUREKA_REST** en el puerto **8088** (`C:\inetpub\eureka_rest`, con el panel) y la regla de firewall "EUREKA REST 8088"; el segundo publica la web en **EUREKA_REST_WEB :5088**. Como el API entra a SQL Server con el login `monster`, no hace falta dar permisos al usuario de IIS.

**Levantar el servicio ya publicado (cmd como administrador).** Si los sitios están detenidos o se reinició la PC:
```bat
%windir%\system32\inetsrv\appcmd start apppool /apppool.name:EUREKA_REST
%windir%\system32\inetsrv\appcmd start site /site.name:EUREKA_REST
%windir%\system32\inetsrv\appcmd start apppool /apppool.name:EUREKA_REST_WEB
%windir%\system32\inetsrv\appcmd start site /site.name:EUREKA_REST_WEB
%windir%\system32\inetsrv\appcmd list site
```
(`appcmd` no está en el PATH: se escribe con la ruta completa o después de `cd /d %windir%\system32\inetsrv`.)

Si cambió la red, ver la IPv4 del Wi-Fi con `ipconfig` y cambiarla en la web publicada (o desde su login, **⚙ Servidor · cambiar**). En el comando, reemplazar `10.40.65.203` por la IP nueva:
```bat
powershell -NoProfile -Command "$f='C:\inetpub\eureka_rest_web\appsettings.json'; $j=Get-Content $f -Raw | ConvertFrom-Json; $j.ServidorRest.Host='10.40.65.203'; $j | ConvertTo-Json -Depth 5 | Set-Content $f -Encoding UTF8"
%windir%\system32\inetsrv\appcmd recycle apppool /apppool.name:EUREKA_REST_WEB
```
Enlaces: panel y API `http://IP:8088/` · cliente web `http://IP:5088/`. Los sitios del TG.1.2 SOAP (`EUREKA` :8087 y `EUREKA_WEB` :5087) son independientes: estos comandos no los tocan.

**Publicación manual (como la pide el ingeniero):**
1. Visual Studio **como administrador** → abrir el servidor → configuración **Release** → clic derecho en el proyecto → **Publicar** → **Carpeta** → `C:\inetpub\eureka_rest` (el perfil ya está en `Properties/PublishProfiles/FolderProfile.pubxml`).
2. Administrador de IIS → **Grupos de aplicaciones** → **Agregar**: nombre `EUREKA_REST`, **.NET CLR v4.0**, canalización **Integrada**.
3. **Sitios** → **Agregar sitio web**: nombre `EUREKA_REST`, grupo `EUREKA_REST`, ruta física `C:\inetpub\eureka_rest`, `http`, *Todas las no asignadas*, puerto `8088`.
4. Firewall: regla de entrada para el puerto TCP **8088**.
5. Probar desde otro equipo de la misma WiFi: `http://IP:8088/` (panel) y `http://IP:8088/api/eurekabank/estado` (JSON).

## Casos de prueba

| # | Caso | Entrada | Resultado esperado |
|---|---|---|---|
| 1 | Login correcto | monster / monster69 | Entra al menú |
| 2 | Login incorrecto | monster / otra | 401 "Credenciales inválidas. Intentos restantes: 2." (lo cuenta el servidor) |
| 2b | Tercer intento fallido | monster / otra (3 veces) | 423 "Cuenta bloqueada: se superaron los 3 intentos. Intentos restantes: 0. Espere 2 minutos." |
| 2c | Sin token | `GET api/eurekabank/cuenta?numero=00100001` sin `Authorization` | 401 "Token inválido o expirado. Inicie sesión." |
| 2d | Token cerrado | `POST logout` y reutilizar el token | 401 `SESION_INVALIDA` |
| 3 | Consultar cuenta | 00100001 | Tarjeta con el saldo y los movimientos |
| 4 | Cuenta inexistente | 99999999 | 409 "La cuenta 99999999 no existe." |
| 5 | Formato de cuenta | 123 | 400 "La cuenta debe tener 8 dígitos (ejemplo: 00100001)." |
| 6 | Depósito | 00100001, 100 | Comprobante con el N.º de movimiento (003) y el nuevo saldo |
| 7 | Saldo insuficiente | retiro 00100001, 50000 | 409 "Saldo insuficiente…" |
| 8 | Cuenta cancelada | retiro en 00300001 | 409 "La cuenta 00300001 no está activa (CANCELADO)." |
| 9 | Transferencia | 00100002 → 00200003, 25 | Movimientos 009 y 008 con referencia cruzada |
| 10 | Transferencia en dólares | 00200003 → 00100001, 1 | Se registra (todas las cuentas son en dólares); fecha con la hora local, no la UTC de RDS |
| 11 | Más de 2 decimales | 1.555 | 400 "El importe admite como máximo 2 decimales." |
| 12 | Importe no numérico (JSON) | `"importe": "abc"` | 400 "El importe debe ser un número…" (los clientes avisan antes de enviar) |
| 13 | IP no permitida en AWS | cualquier operación desde otra red | 503 "No se pudo acceder a la base de datos EUREKABANK_REST en AWS RDS…" |
| 14 | Servidor apagado | — | "No se pudo conectar a http://…:8088. Verifica IP, puerto y red." |
| 15 | Página protegida (web) | `/Banco/Movimientos` sin sesión | Redirección al login |
| 16 | Monitor por cliente | operar desde consola, escritorio, web y móvil | El panel cuenta `CONSOLA`, `ESCRITORIO`, `WEB` y `MOVIL` por separado |
| 17 | Cambiar servidor | `http://192.168.100.2:8088/api/eurekabank/` en el campo de IP | Se separan IP y puerto y el cliente conecta |
| 18 | Cobro QR (taller .NET) | `_herramientas/.../pruebas_t29.py` contra IIS y AWS | 15/15: comercio inactivo, QR inexistente, expirado, cancelado o ya pagado se rechazan; importe alterado → se cobra el del servidor; dos pagos simultáneos → solo uno |

Para las capturas y pruebas se usaron las cuentas 00100001, 00100002 y 00200003. Para volver a los datos iniciales, ejecuta otra vez `03. BDD\crear_bdd.ps1` con el usuario `admin` (solo afecta a `EUREKABANK_REST`).

## Documentación

| Archivo | Contenido |
|---|---|
| `01. UML/01. ERS/ERS_EUREKABANK_RESTFUL_DOTNET_BDD_GR01.docx` | Especificación de requisitos (IEEE 830): 30 RF (RF20–RF30 del mashup, RF27–RF30 del taller .NET) y 9 RNF |
| `01. UML/02. ECUD/ECUD_EUREKABANK_RESTFUL_DOTNET_BDD_GR01.docx` | Casos de uso CU01–CU08 con sus diagramas de casos de uso, actividad y secuencia |
| `01. UML/03. DIAGRAMAS/` | Diagramas en PowerDesigner 16.7: 5 de casos de uso, 4 de actividad, 8 de secuencia, clases y arquitectura |
| `05. DOCUMENTACIÓN/WS_REST_EUREKABANK_DOTNET_BDDNUBE_GRUPO_1.docx` | Documento técnico con el formato de la referencia (181 páginas): AWS RDS, base de datos, servidor, clientes, mashup (QR, mapas y moneda), código y capturas |
| `05. DOCUMENTACIÓN/REST_EUREKABANK_BDD_NUBE_DOTNET_GRUPO_1.pptx` | Manual en presentación (67 diapositivas, con la sección del mashup y del taller .NET) |
| `05. DOCUMENTACIÓN/capturas/` | Capturas reales contra AWS: consola de AWS, BDD (sqlcmd), servidor (panel y respuestas JSON), consola, escritorio, web y móvil (tablet) |

Al abrir el manual en Word, si el índice aparece vacío: clic derecho sobre él → **Actualizar campo**.

Los documentos y diagramas se generan con `_herramientas/generador_documentos_eureka_rest` y `_herramientas/generador_powerdesigner_eureka_rest` (fuera de este repositorio). Las capturas de la consola son de la ventana real (conhost), las del escritorio de la app Windows Forms real, las web y del panel con Chrome automático, y las del móvil de una tablet Samsung SM-P610 con `adb exec-out screencap -p`.

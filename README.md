# Plugins de Jellyfin

Nueve plugins pequeños que añaden cosas útiles a tu servidor Jellyfin: un diario de cine, el resumen del año de cada persona, un blog, reseñas, una lista de pendientes, avisos a los usuarios, notificaciones por Telegram y algunos extras. Son independientes: instala solo los que quieras.

No modifican ningún fichero de Jellyfin: se instalan como plugins normales desde el catálogo. Cuando sale una versión nueva de Jellyfin puede hacer falta actualizar el plugin; los de este repositorio se comprueban contra las versiones nuevas (12.3 y 12.4 ya compilan).

## Qué hace cada uno

| Plugin | Para qué sirve |
|---|---|
| **Diary** (Diario) | Apunta solo las películas que ves, con fecha y nota, y te hace un resumen de tu año. |
| **Blog** | Un blog de cine compartido: borradores, entradas privadas y las carátulas de las películas que mencionas. |
| **Wrapped** (Resumen del año) | Cada persona ve su año de cine y series a pantalla completa, con anuncio en la portada. Necesita Playback Reporting. |
| **Watchlist** (Mi lista) | Tu lista de «para ver», en una pantalla propia. |
| **Reviews** | Reseñas de los usuarios, con estrellas, en cada película. |
| **AdminMessages** | Avisos del administrador a los usuarios, con una campana. |
| **Recomendación Semanal** | Un aviso una vez por semana con una recomendación. |
| **JellyAsk** | Un botón «Pedir película» que deja la petición en el registro de actividad. |
| **Telegram Notifications** | Te avisa por Telegram de lo que pasa en el servidor: contenido nuevo, quién ve qué, accesos, plugins… |

Lo que está pensado para más adelante, en [docs/ROADMAP.md](docs/ROADMAP.md).

## Cómo se ve

Las capturas usan usuarios y datos de ejemplo inventados.

### Diario de cine

Cada película que terminas de ver aparece sola, con su fecha. Puedes ponerle nota, un comentario o cambiar el día. Solo lo ves tú.

![Diario de cine](docs/img/screens/diario.jpg)

### Tu año de cine

Un resumen del año: cuántas películas, cuántas horas, tu mes y tu día de la semana más cinéfilos, géneros, épocas y lo mejor que puntuaste.

![Resumen del año](docs/img/screens/diario-anio.jpg)

### Mi lista

Lo que quieres ver más adelante. Con filtros, orden y un botón «Sorpréndeme».

![Mi lista](docs/img/screens/mi-lista.jpg)

### Blog

Entradas con tus palabras. Si mencionas una película con `@`, sus carátulas salen al final de la entrada, en el orden que tú elijas.

![Entrada del blog](docs/img/screens/blog-entrada.jpg)

Tienes borradores que solo ves tú y puedes publicar en privado (lo ven el autor y el administrador). Cuando una entrada se hace pública ya no puede volver a ser privada.

![Editor del blog](docs/img/screens/blog-editor.jpg)

### En el móvil

![Diario en el móvil](docs/img/screens/diario-movil.jpg)

### En el panel de administración

Cada plugin aparece con su imagen en el panel de plugins, y el Blog, el Diario y los avisos tienen su acceso en el menú.

![Plugins instalados](docs/img/screens/panel-plugins.jpg)

## Cómo instalar

1. En Jellyfin, abre **Panel de control → Complementos → Repositorios** y pulsa **+**.
2. Pon un nombre (el que quieras) y esta dirección:

   ```
   https://github.com/luiscorbachoflores/jellyfin_plugins/raw/main/manifest.json
   ```

3. Ve a **Catálogo**, busca el plugin que quieras (por ejemplo **Diary** o **Blog**) y pulsa **Instalar**.
4. **Reinicia Jellyfin.**
5. Listo. Cada plugin se estrena así:
   - **Diary**: «Mi diario» en el menú de tu usuario (arriba a la derecha), o ve a `#/diary`. Si ya veías películas, pulsa «Traer lo que ya he visto».
   - **Watchlist**: «Mi lista» en el mismo menú. Para añadir algo, pulsa el marcador de su ficha o usa el menú de tres puntos de cualquier carátula.
   - **Blog**: «Blog» en el menú lateral. Si no lo quieres ahí, se desactiva en los ajustes del plugin.
   - **AdminMessages, Recomendación Semanal, Telegram Notifications**: se configuran desde su página en el panel de administración.

Cosas que conviene saber:

- Funcionan en el **cliente web** de Jellyfin. Las aplicaciones nativas (móvil, tele) no muestran estas pantallas.
- Casi todos son para **Jellyfin 12.2**. Reviews y JellyAsk tienen también versión para 10.11.
- Los datos de cada plugin se guardan en la carpeta de plugins de tu servidor, en una base de datos propia. Para quitarlos, desinstala el plugin y borra su carpeta `<Nombre>.Data`.
- Puedes añadir `manifest-staging.json` en vez de `manifest.json` si quieres las versiones nuevas antes.

---

## Detalles técnicos

Lo que sigue es la documentación de cada plugin, para quien quiera saber cómo funcionan por dentro.

Los que llevan interfaz inyectan su propio script en `index.html` mediante un middleware ASP.NET Core en tiempo de respuesta, **sin modificar ningún fichero de jellyfin-web**.

## Reviews

![Reviews](docs/img/plugins/reviews-banner.png)

Añade un bloque de reseñas de usuarios a la página de detalle de cada película o serie: valoración por estrellas en pasos de 0,5, comentario de texto y opción de publicar como usuario identificado de Jellyfin o de forma anónima.

- API REST propia (`GET/POST /Reviews/{itemId}`), almacenamiento SQLite.
- El modo "usuario" verifica el token de sesión en el servidor.

Código en [`src/Reviews`](src/Reviews).

## JellyAsk

![JellyAsk](docs/img/plugins/jellyask-banner.png)

Añade un **botón flotante "Pedir película"** (ya no un enlace en el cajón lateral, que en el cliente web 12.x dejó de ser visible). Abre un formulario con un único campo de texto libre ("Incluye todos los detalles posibles para que podamos encontrar la película"); al enviarlo, registra la petición en el **Activity Log nativo de Jellyfin** (Panel de control → Actividad), visible para cualquier plugin de notificaciones (p. ej. un notificador de Telegram) que escuche esos eventos.

- Requiere sesión Jellyfin válida (no admite modo anónimo).
- API REST propia (`POST /JellyAsk/Request`).
- En Jellyfin 12.x la cabecera `X-Emby-Token` está retirada: el plugin envía `Authorization: MediaBrowser Token="..."` (desde la 1.2.1.0). Cualquier script propio o plugin (p. ej. Reviews) que llame a la API de Jellyfin debe usar esa cabecera en 12.x.

Código en [`src/JellyAsk`](src/JellyAsk).

## Recomendación Semanal (WeeklyPick)

![Recomendación Semanal](docs/img/plugins/weekly-pick-banner.png)

Muestra un aviso emergente, una vez por semana (la semana se reinicia los viernes), con una recomendación personal del dueño de la filmoteca. Se configura desde su página en el panel de plugins.

- Solo para **Jellyfin 12.2** (.NET 10, `Jellyfin.Controller` 12.2.0, targetAbi `12.2.0.0`).
- Instalación: descarga `Jellyfin.Plugin.WeeklyPick.zip` de la [release](https://github.com/luiscorbachoflores/jellyfin_plugins/releases/tag/weeklypick-v1.1.0.0) y descomprímelo en la carpeta `plugins/` de Jellyfin (o añade `manifest-staging.json`, en vez de `manifest.json`, como repositorio), y reinicia Jellyfin.
- El script cliente usa `Authorization: MediaBrowser Token="..."`.

Código en [`src/WeeklyPick`](src/WeeklyPick).

## Blog

![Blog de cine](docs/img/plugins/blog-banner.png)

Blog de cine compartido, al estilo de los blogs clasicos de Blogspot: cualquier usuario con sesion lee y publica entradas (texto, etiquetas, marca de spoilers) y comenta. Pantalla propia en #/blog con columna lateral (buscador, archivo por ano y mes, etiquetas, colaboradores y comentarios recientes). El autor edita y borra lo suyo; un admin puede borrar (no editar) contenido ajeno.

Desde la 1.1: cada usuario tiene sus **borradores** (autoguardado, solo los ve el autor), puede publicar **en privado** (solo el autor y el administrador, que las ve en una pestana aparte) y, una vez publicada en publico, la entrada ya no puede volver a privada. Se **mencionan peliculas** escribiendo @ (autocompletado con la biblioteca) y al final de la entrada salen sus caratulas como acceso rapido, en el orden que elige el autor. Una imagen de portada por entrada, reducida en el navegador y guardada como fichero (no en la base de datos). La configuracion trae una lista de usuarios con acceso mas clara y el plugin aparece en el menu del panel.

- Para **Jellyfin 12.2** (.NET 10, Jellyfin.Controller 12.2.0). Store propio en SQLite (<plugins>/Blog.Data/blog.db); las bases anteriores se migran solas.
- La pantalla se pinta dentro de la ruta comodin de jellyfin-web (#fallbackPage), con su cabecera y tema; todo el texto de usuarios se inserta como texto, nunca como HTML.
- Entrada Blog en el menu lateral mediante menuLinks de /web/config.json (un middleware la anade sin tocar los enlaces del admin). Se puede desactivar en la configuracion del plugin (ShowInMenu).
- API (/Blog): Info, Posts (vistas drafts, private, hidden para admin), Posts/{id}, Posts/{id}/Comments, Comments/{id}, Sidebar, Mentions/{itemId}; 401 sin sesion, 404 si la entrada no es visible para quien pregunta, 409 al intentar volver privada una entrada publica.
- Si esta instalado Reviews 1.6 o superior, la ficha de una pelicula muestra «Mencionada en el blog» con las entradas publicas que la citan.
- Diagnostico: localStorage['blog.debug'] = '1'.
- Tests: dotnet test tests/Jellyfin.Plugin.Blog.Tests y node tests/blog-js/e2e.js (Playwright contra una instancia de pruebas real).

Codigo en [`src/Blog`](src/Blog).

## Diary (Diario de cine)

![Diario](docs/img/plugins/diary-banner.png)

Diario privado de cine por usuario en #/diary, con «Mi diario» en el menu del usuario junto a «Mi lista». Cada pelicula que se termina de ver se apunta sola con su fecha («vista aqui»), igual que las que se marcan como vistas a mano («marcada a mano»); reproducir a medias no cuenta y desmarcar «visto» lo deshace. Cada persona puede cambiar la fecha, puntuar en medias estrellas, escribir un comentario, anadir peliculas que vio fuera y borrar entradas. Un boton trae lo que Jellyfin ya tenia como visto (Jellyfin solo guarda la ultima fecha de cada pelicula, no cada visionado).

**Tu ano de cine** (#/diary/year/AAAA): resumen del ano con peliculas y horas, mosaico de caratulas, mes y dia de la semana grandes, generos, epocas, notas, rachas, primera y ultima pelicula y lo mas visto del servidor (a partir de tres personas).

- Para **Jellyfin 12.2** (.NET 10, Jellyfin.Controller 12.2.0). Store propio en SQLite (<plugins>/Diary.Data/diary.db). Solo usa APIs publicas: el evento IUserDataManager.UserDataSaved y la API HTTP del plugin.
- Privacidad: cada usuario solo ve y modifica su diario (404 si la entrada es de otro). El administrador solo ve cuantas entradas tiene cada usuario en la pagina de configuracion.
- API (/Diary): Entries (GET, POST, PUT y DELETE por id), Year/{ano}, Import, Admin/ImportAll y Admin/Summary; 401 sin sesion.
- Configuracion: horas en las que dos registros de la misma pelicula cuentan como un visionado (12 por defecto) y boton para importar el historial de todos los usuarios.
- Las fechas automaticas usan la zona horaria del servidor.
- Tests: dotnet test tests/Jellyfin.Plugin.Diary.Tests y node tests/blog-js/diary-e2e.js.

Codigo en [`src/Diary`](src/Diary).

## Wrapped (Resumen del año)

El año de cada persona en `/wrapped`: cuánto ha visto, lo más popular que ha visto y lo que se le ha escapado, series recomendadas por sus gustos, el día que más vio, su puesto y una peli recomendada por el administrador. Se publica primero para un piloto o directamente para todos, y se cambian el nombre, el logo, los colores y todas las frases. El administrador tiene los datos de todos en una tabla.

Cómo se calcula y cómo darle un diseño propio, en [docs/WRAPPED.md](docs/WRAPPED.md). Código en [`src/Wrapped`](src/Wrapped).

## AdminMessages

![AdminMessages](docs/img/plugins/admin-messages-banner.png)

Bandeja de avisos persistentes del administrador: desde una pagina del panel ("Mensajes") se crean/editan/borran mensajes (titulo + cuerpo + link opcional) dirigidos a todos los usuarios o a una lista concreta. Cada usuario los ve en un desplegable anclado a un icono de campana en la barra superior, con contador de no leidos, boton "Abrir enlace" si el mensaje lleva uno, y puede marcarlos como leidos. Sin caducidad automatica, unidireccional (el usuario no responde) y sin aviso en vivo por WebSocket en esta v1 — ver [docs/SPECS.md](docs/SPECS.md) (seccion 0002) para el detalle y los defaults asumidos.

El campo Link (spec 0003) absorbe el caso de uso "Announcements" (avisar de que el recap anual esta listo en una URL externa): en vez de un plugin aparte, es un mensaje broadcast con Link a esa URL.

- Para **Jellyfin 12.2** (.NET 10, Jellyfin.Controller/Jellyfin.Model 12.2.0, targetAbi 12.2.0.0) — confirmado en vivo contra un Jellyfin 12.2 real.
- API: POST/GET /AdminMessages y PUT/DELETE /AdminMessages/{id} (admin); GET /AdminMessages/mine y POST /AdminMessages/{id}/read (usuario autenticado). Persistencia SQLite propia.
- El script cliente usa Authorization: MediaBrowser Token="...".
- Validado en vivo (POC): instalacion, permisos 401/403, inyeccion del icono en la barra superior en layout moderno (no se pudo probar legacy/TV).

Codigo en [`src/AdminMessages`](src/AdminMessages).

## Watchlist (Mi lista)

![Mi lista](docs/img/plugins/watchlist-banner.png)

Lista personal "para ver" por usuario (distinta de Favoritos). Se anade/quita con el marcador de la ficha (ocupa el sitio del boton de trailer, que se oculta) o desde el menu de tres puntos de cualquier caratula o ficha (icono more_vert, cubre rejilla y detalle con el mismo selector), y "Mi lista" en el menu del usuario (junto a Perfil/Ajustes) abre la lista, que desde la 1.1 es una pantalla propia (#/watchlist) y no una ventana emergente. Solo cliente web.

- Para **Jellyfin 12.2** (.NET 10, Jellyfin.Controller 12.2.0). Store propio en SQLite (<plugins>/Watchlist.Data/watchlist.db), maximo 500 titulos por usuario; cada usuario solo ve y modifica la suya (ni un admin ve la de otros).
- API: GET /Watchlist, GET|POST|DELETE /Watchlist/Items/{itemId}; 401 sin sesion, 404 si el usuario no puede ver el item, 400 si no es pelicula/serie o se supera el limite.
- La pantalla #/watchlist muestra las caratulas en rejilla con ano, duracion y cuanto hace que se anadieron, filtro por peliculas y series, cuatro ordenes y un boton «Sorprendeme» que abre un titulo al azar de la lista.
- **Acceso de emergencia:** si una version futura de jellyfin-web rompe los anclajes de menu, abre #/home?watchlist=open (parametro watchlist=open en el hash) y se abre la pantalla de la lista.
- Diagnostico: localStorage['watchlist.debug'] = '1' muestra en consola que estrategia de anclaje encajo ([Watchlist] menu: modern-app-user-menu).
- Tests: node tests/blog-js/diary-e2e.js tambien recorre esta pantalla contra una instancia de pruebas real.

Codigo en [`src/Watchlist`](src/Watchlist).

## Telegram Notifications

![Telegram Notifications](docs/img/plugins/telegram-notifications-banner.png)

Avisos del servidor por Telegram (Jellyfin 12.2): contenido añadido y borrado, reproducción, usuarios y accesos,
tareas, plugins y entradas del registro de actividad (para que otros plugins avisen por aquí).

- Un bot y un chat. Eliges **qué** se avisa en general (48 tipos, por grupos) y **de quién**: todos los usuarios por defecto, también
  los que se creen después. A quien le quites la marca tiene carta blanca y no se avisa de lo que hace, y con «Adjust»
  un usuario puede tener su propia lista.
- Los accesos fallidos, los bloqueos y las altas y bajas de usuarios avisan siempre que estén marcados, también de quien tiene carta blanca.
- Avisa también de lo que hacen otros plugins de este repositorio: peticiones de JellyAsk, Watchlist, Blog y Reviews.
  No depende de ellos: si alguno no está instalado, simplemente no llega su aviso
  ([cómo funciona](docs/ACTIVIDAD.md)). JellyAsk y Reviews pueden además mandar Telegram por su cuenta: si activas
  aquí sus avisos, vacía el bot en su configuración para no recibirlos dobles.
- Proxy HTTP opcional y una dirección pública distinta para los enlaces de los mensajes.
- Los episodios añadidos a la vez se juntan en un solo aviso, con póster.
- El progreso de reproducción se avisa como mucho una vez cada 10 minutos (se puede cambiar).
- Importa el bot, los avisos, los textos, el proxy y las direcciones de «Telegram Notifier» con un botón, sin pisar lo ya configurado. Con
  los dos plugins activos los avisos llegarían duplicados.
- Para añadir un aviso: una línea en `Core/EventCatalog.cs` y publicar un `Notice` con esa clave.

Los textos se editan en la página, en «Message texts», con vista previa. Admiten el
[HTML de Telegram](https://core.telegram.org/bots/api#html-style) y estos campos; una línea cuyos campos están todos
vacíos no se envía:

| Avisos | Campos |
| --- | --- |
| Biblioteca y reproducción | `{name}` `{year}` `{genres}` `{overview}` `{duration}` `{mediatype}` `{link}` (salvo en borrados) |
| Temporadas y episodios | además `{series}` `{season}` `{episode}` `{code}` (S01E02; temporadas, solo `{series}` y `{season}`) |
| Música | además `{artist}` |
| Reproducción | además `{user}` `{device}` `{client}` `{playmethod}` `{progress}` |
| Live TV | `{user}` `{name}` (canal) `{program}` (lo que emite, si hay guía) `{device}` `{client}` |
| Accesos y sesiones | `{user}` `{device}` `{client}` `{ip}` |
| Usuarios | `{user}` |
| User Data Saved | los de biblioteca, `{user}` y `{action}` |
| Plugins | `{name}` `{version}` `{changelog}` `{detail}` (error) |
| Tareas y subtítulos | `{name}` `{detail}`; en tareas también `{description}` `{category}` `{progress}` |
| Otros plugins | `{user}` `{text}` `{detail}`; en Watchlist y Reviews también los de biblioteca |
| Arranque del servidor | `{version}` |
| Registro de actividad | `{name}` `{overview}` `{type}` |

Compilar y probar (dentro de docker, en la máquina de desarrollo, como el resto de plugins):

```bash
docker run --rm --user "$(id -u):$(id -g)" -e HOME=/tmp -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/Jellyfin.Plugin.TelegramNotifications.Tests
docker run --rm --user "$(id -u):$(id -g)" -e HOME=/tmp -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet build src/TelegramNotifications -c Release
# servidor desechable + Telegram falso; nunca contra el servidor real
python3 tests/telegram_notifications_e2e.py /tmp/telegram-notifications-e2e src/TelegramNotifications/bin/Release/net10.0/Jellyfin.Plugin.TelegramNotifications.dll
```

Código en [`src/TelegramNotifications`](src/TelegramNotifications).

## Desarrollo

Cada plugin es un proyecto .NET independiente:

```
cd src/Reviews   # o src/JellyAsk
dotnet build -c Release -o build
```

El resultado en `build/` incluye el DLL del plugin y sus dependencias. Para desplegar manualmente, copia el contenido a `config/plugins/<Nombre>_<version>/` de tu instancia de Jellyfin.

Para empaquetar una tanda para Jellyfin 12.2 (zips en dist/ y entradas nuevas en manifest.json y manifest-staging.json) esta `scripts/release.py`: `python3 scripts/release.py Blog Diary Watchlist`. No sube nada; las releases de GitHub se crean despues con los zips.

Para comprobar pronto si una version nueva de Jellyfin rompe un plugin, compila contra ella: `dotnet build src/Diary -c Release -p:JellyfinVersion=12.4.0` (los plugins para 12.x aceptan ese parametro). Compilan contra 12.3.0 y 12.4.0.

## Compatibilidad

Reviews y JellyAsk: probados contra Jellyfin **10.11.11**. El anclaje visual usa clases del cliente web oficial (`.itemDetailPage`, `.overview-controls`, `.mainDrawer-scrollContainer`, `.btnSettings`); si una versión futura de Jellyfin cambia esa estructura, solo haría falta actualizar el JS correspondiente (`src/Reviews/wwwroot/reviews.js` o `src/JellyAsk/wwwroot/jellyask.js`), no el resto del plugin.

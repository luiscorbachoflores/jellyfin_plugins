# Wrapped

El resumen del año de cada persona, a pantalla completa, en `/wrapped`. Se anuncia en la portada y tiene su entrada en el
menú del usuario.

## Qué necesita

- Jellyfin 12.2 y el plugin **Playback Reporting**, que es quien guarda el historial. Sin él no hay datos.
- Los clientes que cargan la web de Jellyfin desde el servidor (navegador y aplicaciones de móvil que la usan). Las
  aplicaciones de tele con interfaz propia no lo muestran.

## Cómo se calcula

- Solo cuenta lo reproducido en el servidor, no lo marcado como visto a mano. Una peli o un episodio cuenta si se ha visto
  el 70 %, o el 40 % si además está marcado como visto.
- Popular es lo que han visto al menos dos personas ese año.
- Las series recomendadas salen de comparar los géneros de lo que ha visto cada uno con las que no ha empezado.
- El puesto sale de las horas. A cada persona se le dice el suyo y de cuántos: solo cuentan quienes vieron algo ese año, no todas las cuentas. Nada de los demás.
- Al final sale una peli elegida por el administrador en los ajustes («Recomendación final»): la primera de su lista que esa persona no tenga marcada como vista y, si las ha visto todas, una de la lista al azar, siempre la misma para esa persona. Solo entran las que esa persona puede ver.
- Si un fichero se mueve o se recodifica, Jellyfin le da otro id. Las pelis se vuelven a encontrar por el título.

## Publicarlo

En **Panel de control → Resumen del año** se elige quién lo ve: nadie todavía, solo un piloto o todos. El administrador
puede entrar siempre. En la misma página están los datos de todos, en una tabla, y qué cuentas no puntúan.

Cada visita queda en el registro de actividad como `WrappedOpened` (ver [ACTIVIDAD.md](ACTIVIDAD.md)), así que Telegram
Notifications puede avisar.

## Hacerlo tuyo

Desde la configuración se cambian el título, el nombre del servidor, el logo, los colores y todas las frases.

Para ir más lejos, el diseño entero se puede sustituir sin tocar el plugin. Lo que haya en
`<plugins>/Wrapped.Data/design/` tiene preferencia, fichero a fichero:

| Fichero | Qué es |
| --- | --- |
| `arte.js` | Los dibujos en SVG: el cubo y sus dos mitades, la nube, el logotipo |
| `textos.json` | Las frases y cómo se llaman en la página de ajustes |
| `stage.html` | La experiencia completa. Recibe los datos en `window.WRAPPED` |
| `promo.html` | El anuncio de la portada |

Las actualizaciones no tocan esa carpeta. Con cambiar `arte.js` y `textos.json` basta para darle otra identidad y seguir
recibiendo las mejoras del resto.

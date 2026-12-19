# Roadmap

Plugins pensados para más adelante. Ninguno se puede instalar hoy desde el catálogo. Antes de retomar uno, escribe su
spec en [SPECS.md](SPECS.md).

Los dos primeros tuvieron una versión 1.0.1.0 que se retiró por no estar acabada. Su código sigue en el historial:
`git checkout 9d6f17c -- src/LanguageBadges src/SearchNotifier`.

## Language Badges

**Estado:** aplazado.

Ver de un vistazo en qué idioma está cada película o serie.

- Etiquetas de audio (`ES`, `EN`, `LAT`…) sobre la carátula en inicio, biblioteca y búsqueda, con los idiomas
  preferidos resaltados.
- Línea «Audio / Subtítulos» en la ficha. Las series suman los idiomas de sus episodios.
- Solo cliente web: las aplicaciones nativas no las muestran.

**Por definir al retomarlo:** qué falta para darlo por acabado y si las etiquetas se ven en todas las pantallas o solo en la ficha.

## Search Notifier

**Estado:** aplazado.

Que el administrador sepa qué busca la gente y, sobre todo, qué busca y no encuentra.

- Detecta las búsquedas de cualquier cliente y junta el «buscar mientras escribes» en una sola.
- Guarda usuario, término, número de resultados y fecha, y lo anota en el registro de actividad.
- Opción para avisar solo de las búsquedas sin resultados.

**Por definir al retomarlo:** si sigue haciendo falta el webhook propio, porque Telegram Notifications ya puede reenviar
entradas del registro de actividad, y cómo se informa a los usuarios de que sus búsquedas quedan registradas.

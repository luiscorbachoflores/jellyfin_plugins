# Avisos entre plugins: el registro de actividad

Los plugins de este repositorio no se llaman entre sí. Quien quiere contar algo lo escribe en el registro de actividad de
Jellyfin (`IActivityManager.CreateAsync`), y quien quiere avisar lo lee de ahí (`IActivityManager.EntryCreated`). Se puede
quitar cualquiera sin tocar los demás: si falta el que escribe, no hay aviso; si falta el que lee, queda la entrada en
Panel de control → Actividad.

## Tipos

| Tipo | Plugin | Elemento (`ItemId`) | Detalle (`ShortOverview`) | Texto (`Overview`) |
| --- | --- | --- | --- | --- |
| `JellyAskRequest` | JellyAsk | – | quién lo pide | la petición |
| `JellyAskFulfilled` | JellyAsk | el título | quién lo pidió | nombre y año del título |
| `WatchlistAdded` | Watchlist | el título | – | – |
| `WatchlistRemoved` | Watchlist | el título | – | – |
| `BlogPostPublished` | Blog | – | – | título de la entrada |
| `BlogCommentAdded` | Blog | – | título de la entrada | el comentario |
| `ReviewAdded` | Reviews | el título | nota (`4.5/5`) | la reseña |
| `WrappedOpened` | Wrapped | – | título del resumen | – |

`UserId` es quien lo hace, salvo en `JellyAskFulfilled`, donde es quien pidió el título: AdminMessages le deja un mensaje. El nombre de la entrada (`Name`) es una frase completa, para que se entienda en el panel.

## Reglas

- **No cambies un tipo ya publicado:** es el contrato. Si hace falta otra cosa, añade un tipo nuevo.
- **Nada privado:** el registro lo ven todos los administradores. El Blog no anota borradores ni entradas privadas, el
  Diario no anota nada y una reseña anónima va sin nombre y sin `UserId`.
- **Que no rompa nada:** si no se puede escribir la entrada, la acción del usuario tiene que funcionar igual.

## Añadir un aviso

1. En el plugin que escribe, crea la entrada con su tipo y añádela a la tabla.
2. En Telegram Notifications, una línea en `Core/EventCatalog.cs` con ese tipo. Sin esa línea también se puede avisar:
   basta con escribir el tipo en «Activity log types to forward».

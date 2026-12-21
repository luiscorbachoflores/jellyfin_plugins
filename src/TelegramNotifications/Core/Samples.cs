using System.Collections.Generic;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>Datos de ejemplo para la vista previa de los textos en la página.</summary>
public static class Samples
{
    public static Notice For(string key)
    {
        var notice = new Notice(key)
            .With("user", "marta").With("device", "Living room TV").With("client", "Jellyfin Web").With("ip", "192.0.2.10")
            .With("playmethod", "DirectPlay").With("progress", "45% watched").With("action", "marked as favorite")
            .With("genres", "Drama, Mystery").With("overview", "A short description of the title.").With("duration", "1:52:00")
            .With("mediatype", "Video").With("link", "https://jellyfin.example/web/#/details?id=1");
        var kind = key.Split('.')[0];
        switch (kind)
        {
            case "episode" or "season":
                notice.With("series", "Example series").With("name", kind == "season" ? "Season 1" : "The first one")
                    .With("season", "01").With("episode", "02").With("code", kind == "season" ? null : "S01E02").With("year", "2021");
                break;
            case "album" or "song":
                notice.With("artist", "Example artist").With("name", kind == "album" ? "Example album" : "Example song").With("year", "2019");
                break;
            case "channel":
                notice.With("name", "Example channel").With("program", "Evening news");
                break;
            case "plugin":
                notice.With("name", "Example plugin").With("version", "1.2.0.0").With("changelog", "What is new.").With("detail", "Error message");
                break;
            case "task":
                notice.With("name", "Scan Media Library").With("detail", "Duration: 2 min").With("description", "Looks for new files.")
                    .With("category", "Library").With("progress", "100");
                break;
            case "server":
                notice.With("version", "12.2.0");
                break;
            case "activity":
                notice.With("name", "Something happened").With("overview", "Details of the entry").With("type", "ExampleType");
                break;
            default:
                notice.With("name", "Example film").With("year", "2021").With("text", key == "jellyask.request" ? "Another film" : "Loved it.")
                    .With("detail", key switch { "review.added" => "4.5/5", "subtitle.failed" => "Error message", _ => "My top ten" });
                break;
        }

        if (key == "blog.post")
        {
            notice.With("text", "My top ten");
        }

        return notice;
    }

    /// <summary>Campos con valor para ese aviso, para enseñarlos en la página.</summary>
    public static IEnumerable<string> Fields(string key)
    {
        var template = EventCatalog.Find(key)?.Template ?? string.Empty;
        foreach (var field in For(key).Fields.Keys)
        {
            if (template.Contains("{" + field + "}"))
            {
                yield return field;
            }
        }
    }
}

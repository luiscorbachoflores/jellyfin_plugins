using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Jellyfin.Plugin.JellyAsk.Api;

/// <summary>Una petición. Estados: pending, resolved o dismissed.</summary>
public class TitleRequest
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string UserId { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public string Status { get; set; } = RequestStore.Pending;

    public string? ItemId { get; set; }

    public string? ItemName { get; set; }

    public bool Notified { get; set; }
}

/// <summary>
/// Las peticiones, en un JSON. El registro de actividad no sirve de almacén porque Jellyfin lo vacía
/// al cabo de unas semanas. Sin tipos de Jellyfin, para poder probarlo.
/// </summary>
public class RequestStore
{
    public const string Pending = "pending";
    public const string Resolved = "resolved";
    public const string Dismissed = "dismissed";

    private readonly string _path;
    private readonly object _gate = new();
    private Data? _data;

    public RequestStore(string path) => _path = path;

    public bool NeedsImport
    {
        get
        {
            lock (_gate)
            {
                return !Load().Imported;
            }
        }
    }

    public IReadOnlyList<TitleRequest> All()
    {
        lock (_gate)
        {
            return Load().Requests.OrderByDescending(r => r.CreatedUtc).ToList();
        }
    }

    public TitleRequest? Find(string id)
    {
        lock (_gate)
        {
            return Load().Requests.FirstOrDefault(r => r.Id == id);
        }
    }

    public void Add(string userId, string text, DateTime createdUtc)
    {
        lock (_gate)
        {
            Load().Requests.Add(new TitleRequest { UserId = userId, Text = text, CreatedUtc = createdUtc });
            Save();
        }
    }

    /// <summary>Trae una sola vez las peticiones anteriores a este almacén, sin repetir las que ya estén.</summary>
    public void Import(IEnumerable<TitleRequest> old)
    {
        lock (_gate)
        {
            var data = Load();
            if (data.Imported)
            {
                return;
            }

            data.Requests.AddRange(old.Where(o => !data.Requests.Any(r =>
                r.UserId == o.UserId && r.Text == o.Text && (r.CreatedUtc - o.CreatedUtc).Duration() < TimeSpan.FromMinutes(1))).ToList());
            data.Imported = true;
            Save();
        }
    }

    /// <summary>Cambia una petición solo si está en el estado esperado; así no se avisa dos veces.</summary>
    public bool Change(string id, string from, Action<TitleRequest> change)
    {
        lock (_gate)
        {
            var request = Load().Requests.FirstOrDefault(r => r.Id == id && r.Status == from);
            if (request is null)
            {
                return false;
            }

            change(request);
            Save();
            return true;
        }
    }

    private Data Load() => _data ??= File.Exists(_path)
        ? JsonSerializer.Deserialize<Data>(File.ReadAllText(_path)) ?? new Data()
        : new Data();

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data));
        File.Move(temp, _path, true);
    }

    private sealed class Data
    {
        public bool Imported { get; set; }

        public List<TitleRequest> Requests { get; set; } = new();
    }
}

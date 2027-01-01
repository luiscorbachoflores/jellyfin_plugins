#!/usr/bin/env python3
"""
Prueba de extremo a extremo de Telegram Notifications con un Jellyfin DESECHABLE y un Telegram falso.

  python3 tests/telegram_notifications_e2e.py <carpeta_de_trabajo> <Jellyfin.Plugin.TelegramNotifications.dll>

No usar nunca contra un servidor real. Necesita docker y la imagen jellyfin/jellyfin:12.2.
"""
import hashlib
import http.server
import io
import json
import os
import shutil
import signal
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
import zipfile

PW = os.environ["E2E_PASSWORD"]  # contraseña de los usuarios de prueba

WORK, DLL = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
NAME, PORT, FAKE = "telegram-notifications-e2e", 8197, 8198
BASE = f"http://127.0.0.1:{PORT}"
AUTH = 'MediaBrowser Client="e2e", Device="cli", DeviceId="e2e", Version="1"'
received, proxied = [], []
OLD_USER = "99999999-2222-3333-4444-555555555555"
DUMMY = "11111111-2222-3333-4444-555555555555"
zipped = io.BytesIO()
with zipfile.ZipFile(zipped, "w") as z:
    z.writestr("meta.json", json.dumps({"guid": DUMMY, "name": "Relleno", "version": "1.0.0.0", "targetAbi": "12.0.0.0",
                                        "status": "Active", "assemblies": []}))
ZIP = zipped.getvalue()
REPO = f"http://host.docker.internal:{FAKE}/manifest.json"
MANIFEST = [{"guid": DUMMY, "name": "Relleno", "overview": "x", "description": "x", "owner": "e2e", "category": "General",
             "versions": [{"version": "1.0.0.0", "targetAbi": "12.0.0.0", "checksum": hashlib.md5(ZIP).hexdigest(),
                           "sourceUrl": f"http://host.docker.internal:{FAKE}/relleno.zip", "changelog": "x",
                           "timestamp": "2026-01-01T00:00:00Z"}]}]


class FakeTelegram(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        body = self.rfile.read(int(self.headers["Content-Length"])).decode("utf-8", "replace")
        if self.path.startswith("http://"):  # petición a través del proxy, con usuario y contraseña
            if not self.headers.get("Proxy-Authorization"):
                self.send_response(407)
                self.send_header("Proxy-Authenticate", 'Basic realm="e2e"')
                self.end_headers()
                return
            proxied.append(self.headers["Proxy-Authorization"])
        if "ROTA" in body and "parse_mode" in body:  # lo que contesta Telegram a una etiqueta sin cerrar
            self.send_response(400)
            self.end_headers()
            self.wfile.write(b'{"ok":false,"description":"Bad Request: can\'t parse entities"}')
            return
        received.append((self.path.rsplit("/", 1)[-1], body))
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b'{"ok":true}')

    def do_GET(self):  # repositorio de plugins de mentira
        body = ZIP if self.path.endswith(".zip") else json.dumps(MANIFEST).encode()
        self.send_response(200)
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *a):
        pass


def call(method, path, body=None, token=None):
    head = {"Authorization": AUTH + (f', Token="{token}"' if token else ""), "Content-Type": "application/json"}
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(BASE + path, data=data, method=method, headers=head)
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            txt = r.read().decode()
            return r.status, json.loads(txt) if txt.strip() else None
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode()


def wait(what, fn, seconds=90):
    end = time.time() + seconds
    while time.time() < end:
        try:
            value = fn()
            if value:
                return value
        except (OSError, ValueError):
            pass
        time.sleep(2)
    raise SystemExit(f"TIEMPO AGOTADO: {what}")


def got(text):
    return any(text in body for _, body in list(received))


def docker(*args):
    return subprocess.run(["docker", *args], check=True, capture_output=True, text=True).stdout


def main():
    signal.signal(signal.SIGTERM, lambda *a: sys.exit("cortado"))  # para que limpie igualmente
    shutil.rmtree(WORK, ignore_errors=True)
    plugin = f"{WORK}/config/plugins/TelegramNotifications_1.0.0.0"
    for d in (plugin, f"{WORK}/config/plugins/configurations", f"{WORK}/cache", f"{WORK}/media/Movies", f"{WORK}/media/Shows"):
        os.makedirs(d, exist_ok=True)
    shutil.copy(DLL, plugin)
    with open(f"{WORK}/config/plugins/configurations/Jellyfin.Plugin.TelegramNotifier.xml", "w") as f:
        f.write("<PluginConfiguration><ServerUrl>http://ejemplo</ServerUrl><ServerDisplayUrl>ver.ejemplo</ServerDisplayUrl>"
                f"<ProxyEnabled>true</ProxyEnabled><ProxyHost>host.docker.internal</ProxyHost><ProxyPort>{FAKE}</ProxyPort>"
                "<ProxyUsername>u</ProxyUsername><ProxyPassword>p</ProxyPassword><UserConfigurations><UserConfiguration>"
                f"<UserId>{OLD_USER}</UserId>"
                "<UserName>importado</UserName><BotToken>2:y</BotToken><ChatId>9</ChatId><EnableUser>true</EnableUser>"
                "<SessionStart>true</SessionStart>"
                "<SessionStartStringMessage>{eventArgs.Argument.UserName} &lt;3</SessionStartStringMessage>"
                "</UserConfiguration></UserConfigurations></PluginConfiguration>")

    server = http.server.ThreadingHTTPServer(("0.0.0.0", FAKE), FakeTelegram)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    subprocess.run(["docker", "rm", "-f", NAME], capture_output=True)
    docker("run", "-d", "--name", NAME, "--cpus", "2", "--memory", "1g", "--user", f"{os.getuid()}:{os.getgid()}",
           "-p", f"127.0.0.1:{PORT}:8096", "--add-host", "host.docker.internal:host-gateway",
           "-v", f"{WORK}/config:/config", "-v", f"{WORK}/cache:/cache", "-v", f"{WORK}/media:/media",
           "jellyfin/jellyfin:12.2")
    try:
        run_checks()
    finally:
        with open(f"{WORK}/jellyfin.log", "w") as f:
            p = subprocess.run(["docker", "logs", NAME], capture_output=True, text=True)
            f.write(p.stdout + p.stderr)
        subprocess.run(["docker", "rm", "-f", NAME], capture_output=True)
        with open(f"{WORK}/received.txt", "w") as f:
            f.write("\n=====\n".join(f"{m}\n{b}" for m, b in received))
        server.shutdown()
    with open(f"{WORK}/jellyfin.log") as f:
        log = f.read()
    if "bot1:x" in log or "bot2:y" in log:
        raise SystemExit("el token del bot aparece en el log de Jellyfin")
    print("OK    el token no sale en el log")
    print("TODO OK")


def run_checks():
    wait("arranque", lambda: call("GET", "/System/Info/Public")[0] == 200, 180)
    wait("asistente", lambda: call("POST", "/Startup/Configuration", {"UICulture": "es", "MetadataCountryCode": "ES",
                                                                     "PreferredMetadataLanguage": "es"})[0] < 300)
    call("GET", "/Startup/User")
    call("POST", "/Startup/User", {"Name": "admin", "Password": PW})
    call("POST", "/Startup/RemoteAccess", {"EnableRemoteAccess": True, "EnableAutomaticPortMapping": False})
    call("POST", "/Startup/Complete")
    status, auth = call("POST", "/Users/AuthenticateByName", {"Username": "admin", "Pw": PW})
    assert status == 200, auth
    token = auth["AccessToken"]

    plugins = call("GET", "/Plugins", token=token)[1]
    mine = [p for p in plugins if p["Name"] == "Telegram Notifications"]
    assert mine and mine[0]["Status"] == "Active", f"plugin no activo: {mine}"
    pid = mine[0]["Id"]
    events = call("GET", "/TelegramNotifications/Events", token=token)[1]
    print("avisos disponibles:", len(events))
    status, res = call("POST", "/TelegramNotifications/Import", token=token)
    print("importar:", status, res)
    assert status == 200 and res["Imported"] is True

    config = call("GET", f"/Plugins/{pid}/Configuration", token=token)[1]
    assert (config["BotToken"], config["ChatId"], config["Recipients"]) == ("2:y", "9", []), "bot importado"
    assert "session.started" in config["Events"] and "auth.ok" not in config["Events"] and "server.started" in config["Events"], config["Events"]
    assert config["Templates"] == [{"Key": "session.started", "Text": "{eventArgs.Argument.UserName} &lt;3"}], config["Templates"]
    assert (config["ServerDisplayUrl"], config["ProxyPort"], config["ProxyUsername"]) == ("ver.ejemplo", FAKE, "u"), "importación"

    # con proxy: el nombre del servidor no existe, así que solo puede llegar a través de él
    config.update(ApiBaseUrl="http://telegram.invalid", LibraryDelaySeconds=5, ActivityTypes="UserPasswordChanged", ProgressMinutes=0)
    config.update(
        BotToken="1:x", ChatId="42", Events=[e["Key"] for e in events],
        Templates=[{"Key": "movie.play", "Text": "LEGACY {eventArgs.Users[0].Username} {eventArgs.Item.Name} {duration}"},
                      {"Key": "user.created", "Text": "<b>ROTA {user}"}])
    assert call("POST", f"/Plugins/{pid}/Configuration", config, token)[0] < 300
    assert call("POST", "/TelegramNotifications/Test", token=token)[1] == {"Sent": True}
    assert proxied == ["Basic dTpw"], f"no ha pasado por el proxy: {proxied}"
    print("OK    proxy con usuario y contraseña")

    config.update(ApiBaseUrl=f"http://host.docker.internal:{FAKE}", ProxyEnabled=False)
    assert call("POST", f"/Plugins/{pid}/Configuration", config, token)[0] < 300
    assert call("POST", "/TelegramNotifications/Test", token=token)[1] == {"Sent": True}
    assert len(proxied) == 1, "con el proxy apagado no se puede usar"
    preview = call("POST", "/TelegramNotifications/Preview", {"Key": "movie.play", "Text": "{eventArgs.Users[0].Username} <b>{year}</b>"}, token)
    assert preview == (200, {"Html": "marta <b>2021</b>"}), preview

    docker("restart", NAME)
    wait("aviso de arranque", lambda: got("is up and running"), 180)
    wait("api tras reiniciar", lambda: call("GET", "/Users", token=token)[0] == 200, 60)
    assert call("GET", "/TelegramNotifications/Events")[0] == 401, "la API tiene que exigir sesión"

    call("POST", "/Users/New", {"Name": "ana", "Password": PW}, token)
    call("POST", "/Users/AuthenticateByName", {"Username": "ana", "Pw": "mala"})
    call("POST", "/Users/AuthenticateByName", {"Username": "ana", "Pw": PW})

    docker("exec", NAME, "mkdir", "-p", "/media/Movies/Prueba (2020)")
    docker("exec", NAME, "/usr/lib/jellyfin-ffmpeg/ffmpeg", "-loglevel", "error", "-f", "lavfi", "-i",
           "testsrc=duration=60:size=320x240:rate=10", "-c:v", "mpeg4", "/media/Movies/Prueba (2020)/Prueba (2020).mp4")
    with open(f"{WORK}/media/Movies/Prueba (2020)/Prueba (2020).nfo", "w") as f:
        f.write("<movie><title>Prueba</title><year>2020</year><plot>Argumento de prueba.</plot></movie>")
    q = urllib.parse.urlencode({"name": "Pelis", "collectionType": "movies", "paths": "/media/Movies", "refreshLibrary": "true"})
    call("POST", "/Library/VirtualFolders?" + q, {"LibraryOptions": {}}, token)
    movie = wait("escaneo", lambda: call("GET", "/Items?Recursive=true&IncludeItemTypes=Movie", token=token)[1]["Items"])[0]
    wait("aviso de película", lambda: got("New movie"), 120)

    play = {"ItemId": movie["Id"], "PlaySessionId": "s1", "PositionTicks": 0}
    print("play", call("POST", "/Sessions/Playing", play, token)[0])
    print("progreso", call("POST", "/Sessions/Playing/Progress", dict(play, PositionTicks=150_000_000), token)[0])
    wait("aviso de progreso", lambda: got("is watching"), 30)
    print("stop", call("POST", "/Sessions/Playing/Stopped", dict(play, PositionTicks=300_000_000), token)[0])
    print("visto", call("POST", f"/UserPlayedItems/{movie['Id']}", token=token)[0])

    # un canal de Live TV con su guía
    with open(f"{WORK}/media/tv.m3u", "w") as f:
        f.write('#EXTM3U\n#EXTINF:-1 tvg-id="uno" tvg-name="Canal Uno",Canal Uno\nhttp://127.0.0.1:9/uno.ts\n')
    stamp = lambda h: time.strftime("%Y%m%d%H%M%S +0000", time.gmtime(time.time() + h * 3600))  # noqa: E731
    with open(f"{WORK}/media/guia.xml", "w") as f:
        f.write('<?xml version="1.0" encoding="UTF-8"?><tv><channel id="uno"><display-name>Canal Uno</display-name></channel>'
                + "".join(f'<programme start="{stamp(a)}" stop="{stamp(z)}" channel="uno"><title>{n}</title></programme>'
                          for a, z, n in ((-3, -1, "Programa anterior"), (-1, 2, "Telediario &amp; Co"), (2, 4, "Programa siguiente"))) + "</tv>")
    print("sintonizador", call("POST", "/LiveTv/TunerHosts", {"Type": "m3u", "Url": "/media/tv.m3u"}, token)[0])
    print("guía", call("POST", "/LiveTv/ListingProviders?validateListings=false&validateLogin=false",
                       {"Type": "xmltv", "Path": "/media/guia.xml", "EnableAllTuners": True}, token)[0])
    guide = next(x for x in call("GET", "/ScheduledTasks", token=token)[1] if x["Key"] == "RefreshGuide")
    end = time.time() + 150
    channel = None
    while time.time() < end and not channel:
        if call("GET", f"/ScheduledTasks/{guide['Id']}", token=token)[1]["State"] == "Idle":
            call("POST", f"/ScheduledTasks/Running/{guide['Id']}", token=token)
        time.sleep(2)
        found = call("GET", "/LiveTv/Channels?addCurrentProgram=true", token=token)[1]["Items"]
        channel = next((c for c in found if c.get("CurrentProgram")), None)
    assert channel, f"sin canal o sin guía: {found}"
    live = {"ItemId": channel["Id"], "PlaySessionId": "s2", "PositionTicks": 0}
    print("canal", call("POST", "/Sessions/Playing", live, token)[0], call("POST", "/Sessions/Playing/Progress", live, token)[0],
          call("POST", "/Sessions/Playing/Stopped", live, token)[0])

    tasks = call("GET", "/ScheduledTasks", token=token)[1]
    clean = next(t for t in tasks if "Log" in t["Key"] and "Activity" not in t["Key"])
    call("POST", f"/ScheduledTasks/Running/{clean['Id']}", token=token)
    print("borrar película", call("DELETE", f"/Items/{movie['Id']}", token=token)[0])

    season = f"{WORK}/media/Shows/Serie (2021)/Season 01"
    os.makedirs(season)
    subprocess.run(["docker", "exec", NAME, "/usr/lib/jellyfin-ffmpeg/ffmpeg", "-loglevel", "error", "-f", "lavfi", "-i",
                    "testsrc=duration=5:size=320x240:rate=10", "-c:v", "mpeg4", "/tmp/e.mp4"], check=True)
    for n in (1, 2):
        docker("exec", NAME, "cp", "/tmp/e.mp4", f"/media/Shows/Serie (2021)/Season 01/Serie S01E0{n}.mp4")
    q = urllib.parse.urlencode({"name": "Series", "collectionType": "tvshows", "paths": "/media/Shows", "refreshLibrary": "true"})
    call("POST", "/Library/VirtualFolders?" + q, {"LibraryOptions": {}}, token)

    ana = next(u["Id"] for u in call("GET", "/Users", token=token)[1] if u["Name"] == "ana")
    print("contraseña", call("POST", f"/Users/Password?userId={ana}", {"NewPw": PW + "-2"}, token)[0])
    print("borrar usuario", call("DELETE", f"/Users/{ana}", token=token)[0])

    call("POST", "/Repositories", [{"Name": "e2e", "Url": REPO, "Enabled": True}], token)
    q = urllib.parse.urlencode({"assemblyGuid": DUMMY, "version": "1.0.0.0", "repositoryUrl": REPO})
    print("instalar", call("POST", "/Packages/Installed/Relleno?" + q, token=token)[0])
    wait("instalación", lambda: got("Installed Relleno"), 30)
    print("desinstalar", call("DELETE", f"/Plugins/{DUMMY.replace('-', '')}/1.0.0.0", token=token)[0])

    expected = {
        "prueba": "Telegram Notifications test message", "plantilla con HTML roto": "ROTA ana", "acceso fallido": "Failed login",
        "acceso correcto": "logged in", "sesión": "opened a session", "película nueva": "New movie",
        "enlace con la URL pública": "http://ver.ejemplo/web/#/details", "plantilla con campos antiguos": "LEGACY admin Prueba 0:01:00",
        "canal con lo que emite": "is watching live TV\nCanal Uno\nTelediario &amp; Co\n", "canal parado": "stopped watching live TV\nCanal Uno",
        "progreso": "25% watched", "parado": "50% watched", "visto": "marked as watched",
        "tarea": "Task finished", "borrada": "Movie removed", "episodios agrupados": "2 episodes",
        "contraseña": "has a new password", "usuario borrado": "User deleted", "actividad": "📝",
        "instalando": "Installing Relleno", "instalado": "Installed Relleno", "reinicio": "needs a restart",
        "desinstalado": "Uninstalled Relleno", "arranque": "is up and running",
    }
    end = time.time() + 30
    while time.time() < end and not all(got(t) for t in expected.values()):
        time.sleep(3)
    missing = [k for k, t in expected.items() if not got(t)]
    for k, t in expected.items():
        print(("OK   " if got(t) else "FALTA"), k)
    print("mensajes recibidos:", len(received))
    if missing:
        raise SystemExit(f"faltan: {missing}")


if __name__ == "__main__":
    main()

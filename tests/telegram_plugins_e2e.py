#!/usr/bin/env python3
"""
Avisos de los otros plugins del repositorio, y que cada uno siga funcionando si falta otro.
Jellyfin DESECHABLE + Telegram falso; nunca contra un servidor real.

  python3 tests/telegram_plugins_e2e.py <carpeta_de_trabajo> <dist con los zips de scripts/release.py>

Necesita docker, jellyfin/jellyfin:12.2 y los zips de TelegramNotifications, Watchlist, Blog, Reviews y JellyAsk.
"""
import json
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import urllib.parse

WORK, DIST = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.argv[2] = "-"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import telegram_notifications_e2e as t  # noqa: E402

PW = os.environ["E2E_PASSWORD"]  # contraseña de los usuarios de prueba

t.NAME, t.PORT, t.FAKE = "telegram-plugins-e2e", 8297, 8298
t.BASE = f"http://127.0.0.1:{t.PORT}"
PLUGINS = f"{WORK}/config/plugins"
OTHERS = ("JellyAsk", "Watchlist", "Blog", "Reviews")
failed = []


def check(what, ok, extra=""):
    print("OK   " if ok else "FALLA", what, "" if ok else extra)
    if not ok:
        failed.append(what)


def install(name):
    shutil.unpack_archive(f"{DIST}/{name}_12.2.0.zip", f"{PLUGINS}/{name}_test")


def restart():
    """Parado se cambian los plugins; devuelve el instante del nuevo arranque."""
    since = str(int(time.time()))
    t.docker("start", t.NAME)
    started(since)
    return since


def log(since):
    p = subprocess.run(["docker", "logs", "--since", since, t.NAME], capture_output=True, text=True)
    return p.stdout + p.stderr


def started(since):
    t.wait("arranque", lambda: "Startup complete" in log(since), 300)
    t.wait("api", lambda: t.call("GET", "/System/Info/Public")[0] == 200, 60)


def errors(since):
    return [x[:250] for x in log(since).splitlines() if re.search(r"\[(ERR|FTL)\]", x) and "Jellyfin.Plugin" in x]


def login(name):
    return t.call("POST", "/Users/AuthenticateByName", {"Username": name, "Pw": PW})[1]


def got(text, seconds=20):
    end = time.time() + seconds
    while time.time() < end and not t.got(text):
        time.sleep(0.5)
    return t.got(text)


def activity(token, kind):
    return [e for e in t.call("GET", "/System/ActivityLog/Entries?limit=200", token=token)[1]["Items"] if e["Type"] == kind]


def post(title, visibility):
    return {"Title": title, "Body": "Cuerpo de " + title, "Visibility": visibility, "Labels": [], "MentionItemIds": []}


def run():
    started("1")
    t.wait("asistente", lambda: t.call("POST", "/Startup/Configuration", {"UICulture": "es", "MetadataCountryCode": "ES",
                                                                         "PreferredMetadataLanguage": "es"})[0] < 300)
    t.call("GET", "/Startup/User")
    t.call("POST", "/Startup/User", {"Name": "admin", "Password": PW})
    t.call("POST", "/Startup/Complete")
    auth = login("admin")
    admin = auth["AccessToken"]
    t.call("POST", "/Users/New", {"Name": "ana", "Password": PW}, admin)
    ana = login("ana")["AccessToken"]

    found = {p["Name"]: p for p in t.call("GET", "/Plugins", token=admin)[1]}
    check("los cinco plugins activos", all(found.get(n, {}).get("Status") == "Active" for n in OTHERS + ("Telegram Notifications",)), list(found))
    pid = found["Telegram Notifications"]["Id"]
    catalog = t.call("GET", "/TelegramNotifications/Events", token=admin)[1]
    mine = [e["Key"] for e in catalog if e["Section"] == "Other plugins"]
    check("siete avisos de otros plugins", len(mine) == 7, mine)
    config = t.call("GET", f"/Plugins/{pid}/Configuration", token=admin)[1]
    config.update(ApiBaseUrl=f"http://host.docker.internal:{t.FAKE}", ServerUrl="http://ejemplo", Recipients=[{
        "UserId": auth["User"]["Id"], "Name": "admin", "Enabled": True, "BotToken": "1:x", "ChatId": "42", "ThreadId": "",
        "Groups": ["plugin.activity"], "Events": mine + ["server.started", "movie.play"], "Templates": []}], BotToken="", Events=[])
    assert t.call("POST", f"/Plugins/{pid}/Configuration", config, admin)[0] < 300

    # formato de la 1.x: al arrancar se convierte en un solo bot con los avisos que de verdad estaban activos
    t.docker("stop", "-t", "30", t.NAME)
    restart()
    config = t.call("GET", f"/Plugins/{pid}/Configuration", token=admin)[1]
    check("convierte la configuración de la 1.x", (config["BotToken"], config["ChatId"], config["Recipients"], config["Events"])
          == ("1:x", "42", [], mine + ["server.started"]), config["Events"])

    folder = "/media/Movies/Dune & Co (2021)"
    t.docker("exec", t.NAME, "mkdir", "-p", folder)
    t.docker("exec", t.NAME, "/usr/lib/jellyfin-ffmpeg/ffmpeg", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc=duration=5:size=320x240:rate=10",
             "-c:v", "mpeg4", folder + "/Dune & Co (2021).mp4")
    with open(WORK + folder + "/Dune & Co (2021).nfo", "w") as f:
        f.write("<movie><title>Dune &amp; Co</title><year>2021</year><trailer>plugin://plugin.video.youtube/?action=play_video&amp;videoid=dQw4w9WgXcQ</trailer></movie>")
    q = urllib.parse.urlencode({"name": "Pelis", "collectionType": "movies", "paths": "/media/Movies", "refreshLibrary": "true"})
    t.call("POST", "/Library/VirtualFolders?" + q, {"LibraryOptions": {}}, admin)
    # con su título: hasta que lee la ficha, Jellyfin lo llama por el nombre del fichero, «Dune & Co (2021)»
    movie = t.wait("escaneo", lambda: [i for i in t.call("GET", "/Items?Recursive=true&IncludeItemTypes=Movie", token=admin)[1]["Items"]
                                       if i["Name"] == "Dune & Co"], 180)[0]["Id"]

    print("--- 1. todos instalados")
    ask = {"Text": "Quiero <Alien> 3"}
    check("JellyAsk", t.call("POST", "/JellyAsk/Request", ask, ana)[0] < 300 and got("is asking for\nQuiero &lt;Alien&gt; 3"))
    item = "/Watchlist/Items/" + movie
    codes = [t.call(m, item, token=ana)[0] for m in ("POST", "POST", "DELETE", "DELETE")]
    check("Watchlist responde igual que antes", codes == [204] * 4, codes)
    check("Watchlist: añadir", got("<b>ana</b> added to their watchlist\nDune &amp; Co (2021)\nhttp://ejemplo/web/#/details?id="))
    check("Watchlist: quitar", got("<b>ana</b> removed from their watchlist\nDune &amp; Co (2021)"))
    check("Watchlist: repetir no avisa otra vez", [len(activity(admin, "Watchlist" + k)) for k in ("Added", "Removed")] == [1, 1])

    status, draft = t.call("POST", "/Blog/Posts", post("SECRETO-borrador", "draft"), ana)
    check("Blog: crear borrador", status == 200, draft)
    check("Blog: crear privada", t.call("POST", "/Blog/Posts", post("SECRETO-privada", "private"), ana)[0] == 200)
    path = "/Blog/Posts/" + draft["Id"]
    check("Blog: guardar borrador", t.call("PUT", path, post("SECRETO-otra vez", "draft"), ana)[0] == 200)
    check("Blog: publicar", t.call("PUT", path, post("Mis diez", "public"), ana)[0] == 200 and got("published on the blog\nMis diez"))
    check("Blog: editar lo publicado", t.call("PUT", path, post("Mis once", "public"), ana)[0] == 200)
    check("Blog: comentar", t.call("POST", path + "/Comments", {"Body": "Muy buena"}, admin)[0] == 200
          and got("<b>admin</b> commented on “Mis once”\nMuy buena"))
    check("Blog: solo se avisa al publicar", len(activity(admin, "BlogPostPublished")) == 1)

    review = "/Reviews/" + movie
    check("Reviews: con nombre", t.call("POST", review, {"Rating": 4.5, "Comment": "Gran peli", "AsAnonymous": False}, ana)[0] == 200
          and got("<b>ana</b> reviewed\nDune &amp; Co\n4.5/5\n\nGran peli"))
    check("Reviews: anónima", t.call("POST", review, {"Rating": 2, "Comment": "ANON", "AsAnonymous": True}, ana)[0] == 200
          and got("<b>Someone</b> reviewed\nDune &amp; Co\n2/5\n\nANON"))
    anon = [e for e in activity(admin, "ReviewAdded") if e["Overview"] == "ANON"]
    check("Reviews: la anónima no delata a su autor", len(anon) == 1 and "ana " not in anon[0]["Name"] and not re.search("[1-9a-f]", anon[0]["UserId"]), anon)
    everything = json.dumps(t.call("GET", "/System/ActivityLog/Entries?limit=200", token=admin)[1], ensure_ascii=False)
    check("borradores y privadas no aparecen en ningún sitio", "SECRETO" not in everything and not t.got("SECRETO"))
    check("el registro de actividad solo lo ve el administrador", t.call("GET", "/System/ActivityLog/Entries", token=ana)[0] == 403)

    ana_id = next(u["Id"] for u in t.call("GET", "/Users", token=admin)[1] if u["Name"] == "ana")
    def configure(**changes):
        assert t.call("POST", f"/Plugins/{pid}/Configuration", dict(config, **changes), admin)[0] < 300
    configure(ExcludedUserIds=[ana_id])
    t.call("POST", "/JellyAsk/Request", {"Text": "CARTABLANCA"}, ana)
    t.call("POST", "/JellyAsk/Request", {"Text": "del admin"}, admin)
    check("carta blanca: no avisa de ana, sí de los demás", got("is asking for\ndel admin") and not t.got("CARTABLANCA"))
    configure(UserRules=[{"UserId": ana_id, "Events": ["jellyask.request"]}])
    t.call("POST", review, {"Rating": 1, "Comment": "FUERADELISTA", "AsAnonymous": False}, ana)
    t.call("POST", "/JellyAsk/Request", {"Text": "EN LISTA"}, ana)
    check("lista propia: solo lo suyo", got("is asking for\nEN LISTA") and not t.got("FUERADELISTA"))
    configure()
    time.sleep(2)

    print("--- 2. sin Watchlist, Blog ni Reviews")
    saved = t.call("GET", f"/Plugins/{pid}/Configuration", token=admin)[1]
    t.docker("stop", "-t", "30", t.NAME)
    for n in ("Watchlist", "Blog", "Reviews"):
        shutil.rmtree(f"{PLUGINS}/{n}_test")
    t.received.clear()
    since = restart()
    check("avisa del arranque", got("is up and running", 60))
    found = {p["Name"]: p["Status"] for p in t.call("GET", "/Plugins", token=admin)[1]}
    check("Telegram Notifications sigue activo y los otros no están", found.get("Telegram Notifications") == "Active" and "Blog" not in found, found)
    after = t.call("GET", f"/Plugins/{pid}/Configuration", token=admin)[1]
    check("conserva su configuración", after == saved and len(after["Events"]) == 7, after)
    check("la lista de avisos sigue entera", t.call("GET", "/TelegramNotifications/Events", token=admin)[1] == catalog)
    check("Watchlist ya no responde", t.call("POST", item, token=ana)[0] in (404, 405))
    check("JellyAsk sigue avisando", t.call("POST", "/JellyAsk/Request", {"Text": "Otra"}, ana)[0] < 300 and got("is asking for\nOtra"))
    check("sin errores de plugins en el log", not errors(since), errors(since)[:3])

    print("--- 3. vuelven los tres y falta Telegram Notifications")
    t.docker("stop", "-t", "30", t.NAME)
    for n in ("Watchlist", "Blog", "Reviews"):
        install(n)
    shutil.rmtree(f"{PLUGINS}/TelegramNotifications_test")
    t.received.clear()
    since = restart()
    check("Watchlist funciona", [t.call(m, item, token=ana)[0] for m in ("POST", "DELETE")] == [204, 204])
    check("Blog funciona", t.call("POST", "/Blog/Posts", post("Directa", "public"), ana)[0] == 200)
    check("Reviews funciona", t.call("POST", review, {"Rating": 5, "Comment": "", "AsAnonymous": False}, ana)[0] == 200)
    check("JellyAsk funciona", t.call("POST", "/JellyAsk/Request", {"Text": "Tercera"}, ana)[0] < 300)
    check("las entradas quedan en el registro", len(activity(admin, "WatchlistAdded")) == 2 and len(activity(admin, "BlogPostPublished")) == 2)
    check("sin errores de plugins en el log ", not errors(since), errors(since)[:3])
    check("no se ha enviado nada", not t.received)


def main():
    shutil.rmtree(WORK, ignore_errors=True)
    for d in ("config/plugins", "cache", "media"):
        os.makedirs(f"{WORK}/{d}")
    for n in OTHERS + ("TelegramNotifications",):
        install(n)
    server = t.http.server.ThreadingHTTPServer(("0.0.0.0", t.FAKE), t.FakeTelegram)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    subprocess.run(["docker", "rm", "-f", t.NAME], capture_output=True)
    t.docker("run", "-d", "--name", t.NAME, "--cpus", "2", "--memory", "1500m", "--user", f"{os.getuid()}:{os.getgid()}",
             "-p", f"127.0.0.1:{t.PORT}:8096", "--add-host", "host.docker.internal:host-gateway",
             "-v", f"{WORK}/config:/config", "-v", f"{WORK}/cache:/cache", "-v", f"{WORK}/media:/media", "jellyfin/jellyfin:12.2")
    try:
        run()
    finally:
        with open(f"{WORK}/jellyfin.log", "w") as f:
            f.write(log("1"))
        subprocess.run(["docker", "rm", "-f", t.NAME], capture_output=True)
        server.shutdown()
        if failed:
            print("recibido:", *[b[-400:] for _, b in t.received][-15:], sep="\n")
    print("TODO OK" if not failed else f"fallan: {failed}")
    sys.exit(bool(failed))


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""
Comprueba la página de configuración en un navegador, contra el servidor DESECHABLE que deja la prueba e2e.

  1. python3 tests/telegram_notifications_e2e.py /tmp/telegram-notifications-e2e <dll>
  2. docker run -d --rm --name telegram-notifications-ui --user "$(id -u):$(id -g)" -p 127.0.0.1:8197:8096 \\
       --add-host host.docker.internal:host-gateway -v /tmp/telegram-notifications-e2e/config:/config \\
       -v /tmp/telegram-notifications-e2e/cache:/cache -v /tmp/telegram-notifications-e2e/media:/media jellyfin/jellyfin:12.2
  3. python3 tests/telegram_notifications_ui.py <carpeta_para_capturas>   (necesita playwright + chromium)
  4. docker stop telegram-notifications-ui

CHROMIUM=<ruta> usa un navegador ya instalado.
"""
import http.server
import json
import os
import sys
import threading
import urllib.error
import urllib.request

from playwright.sync_api import sync_playwright

BASE, OUT, FAKE = "http://127.0.0.1:8197", sys.argv[1], 8198
P = "#TelegramNotificationsPage "
answer = {"status": 200}
failed = []


class FakeTelegram(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        self.rfile.read(int(self.headers["Content-Length"]))
        self.send_response(answer["status"])
        self.end_headers()
        self.wfile.write(b"{}")

    def log_message(self, *a):
        pass


def check(what, ok, extra=""):
    print("OK   " if ok else "FALLA", what, "" if ok else extra)
    if not ok:
        failed.append(what)


def call(method, path, body=None, token=None):
    head = {"Content-Type": "application/json", "Authorization": 'MediaBrowser Client="ui", Device="cli", DeviceId="ui", Version="1"'
            + (f', Token="{token}"' if token else "")}
    req = urllib.request.Request(BASE + path, json.dumps(body).encode() if body is not None else None, head, method=method)
    with urllib.request.urlopen(req, timeout=30) as r:
        text = r.read()
        return json.loads(text) if text.strip() else None


auth = call("POST", "/Users/AuthenticateByName", {"Username": "admin", "Pw": os.environ["E2E_PASSWORD"]})
for name in ("zoe", "bruno"):
    try:
        call("POST", "/Users/New", {"Name": name, "Password": os.environ["E2E_PASSWORD"]}, auth["AccessToken"])
    except urllib.error.HTTPError:
        pass  # ya existe
stored = {"Servers": [{"Id": auth["ServerId"], "ManualAddress": BASE, "LastConnectionMode": 2,
                       "UserId": auth["User"]["Id"], "AccessToken": auth["AccessToken"]}]}
server = http.server.ThreadingHTTPServer(("0.0.0.0", FAKE), FakeTelegram)
threading.Thread(target=server.serve_forever, daemon=True).start()

with sync_playwright() as p:
    b = p.chromium.launch(executable_path=os.environ.get("CHROMIUM"))
    pg = b.new_page(viewport={"width": 1100, "height": 900})
    errors = []
    # sesión ya iniciada, como la guarda jellyfin-web: el formulario de entrada no es lo que se prueba
    pg.add_init_script(f"if (location.origin === '{BASE}') localStorage.setItem('jellyfin_credentials', {json.dumps(json.dumps(stored))});")
    # jellyfin-web deja sin capturar sus propias consultas canceladas al cambiar de página
    pg.on("pageerror", lambda e: None if "tanstack.query-core" in (e.stack or "") else errors.append(f"{e} {e.stack}"[:400]))

    def load():
        pg.goto("about:blank")
        pg.goto(BASE + "/web/#/home")
        pg.wait_for_function("window.ApiClient && ApiClient.getCurrentUserId()", timeout=60000)
        pg.evaluate("location.hash = '#/configurationpage?name=Telegram%20Notifications'")
        pg.wait_for_function("(document.querySelector('#TelegramNotificationsPage #tnSummary') || {}).textContent", timeout=30000)

    def one(selector):
        return pg.locator(P + selector)

    def ticked(selector):
        return one(selector).evaluate("n => n.checked")

    def summary():
        return one("#tnSummary").inner_text()

    def section(name):
        return one(f"[data-section='{name}']")

    def person(name):
        return one(f".tnPerson:has(span[title='{name}'])")

    def wait_text(selector, text):
        pg.wait_for_function("([s, t]) => document.querySelector(s).textContent.includes(t)", arg=[P + selector, text], timeout=10000)

    load()
    check("siete grupos plegados", one("[data-section]").count() == 7 and one("[data-section][open]").count() == 0)
    check("resumen de partida", "49 of 49" in summary() and "everyone" in summary(), summary())
    check("todos los usuarios marcados", one("[data-person]").count() >= 3 and one("[data-person]:not(:checked)").count() == 0)
    check("bot cargado", one("[data-config=ChatId]").input_value() == "42")
    pg.screenshot(path=OUT + "/arriba.png")

    one("[data-all='']").click()
    check("Nothing lo quita todo", "0 of 49" in summary(), summary())
    section("Library").locator("summary input").click()
    check("una casilla de grupo marca los 14 sin desplegarlo", "14 of 49" in summary() and section("Library").get_attribute("open") is None, summary())
    section("Playback").locator("summary b").click()
    section("Playback").locator("[data-many='movie.play episode.play channel.play']").click()
    check("columna entera en la tabla", ticked("[data-event='movie.play']") and ticked("[data-event='channel.play']") and one("[data-event='channel.progress']").count() == 0 and "17 of 49" in summary(), summary())
    check("grupo a medias", section("Playback").locator("summary input").evaluate("n => n.indeterminate") and "3 of 8" in section("Playback").locator(".tnCount").inner_text())

    person("bruno").locator("input").click()
    check("carta blanca a bruno", " of " in summary().split("about")[1] and person("bruno").locator("button").count() == 0, summary())
    person("zoe").locator("button").click()
    detail = one("#tnDetail")
    check("se abre el ajuste de zoe, igual que el general", detail.is_visible() and ticked("[data-own='movie.play']") and not ticked("[data-own='auth.ok']"))
    check("solo lo que hacen los usuarios", one("[data-own]").count() == 20 and one("[data-own='movie.added']").count() == 0, one("[data-own]").count())
    one("[data-own='auth.ok']").click()
    check("zoe pasa a tener su lista", "1 with their own list" in summary() and person("zoe").locator("button").inner_text() == "Custom", summary())
    detail.scroll_into_view_if_needed()
    pg.screenshot(path=OUT + "/usuarios.png")
    one("#tnFind").fill("zo")
    check("buscador", one("[data-person]").count() == 1)
    one("#tnFind").fill("")

    one("summary:has-text('Message texts')").click()
    one("#tnWhich").select_option("movie.play")
    wait_text("#tnPreview", "marta 0:01:00".split()[0])
    check("texto propio cargado, con los campos que admite", one("#tnText").input_value().startswith("LEGACY") and "{user}" in one("#tnFields").inner_text())
    one("#tnText").fill("<b>{user}</b> ñ & <script>alert(1)</script> {name}\n{nada}")
    wait_text("#tnPreview", "Example film")
    check("vista previa: negrita sí, código no", one("#tnPreview b").inner_text() == "marta" and one("#tnPreview script").count() == 0
          and "<script>alert(1)</script>" in one("#tnPreview").inner_text() and "ñ &" in one("#tnPreview").inner_text(), one("#tnPreview").inner_html())
    one("#tnReset").click()
    wait_text("#tnPreview", "started watching")
    check("Reset this text", one("#tnText").input_value().startswith("▶️"))
    one("#tnWhich").select_option("movie.added")
    one("#tnText").fill("Estreno: {name}")

    with pg.expect_response(lambda r: "/Configuration" in r.url and r.request.method == "POST") as r:
        one("button[type=submit]").click()
    check("guardar", r.value.ok)
    load()
    check("todo sigue tras recargar", "17 of 49" in summary() and "1 with their own list" in summary() and not person("bruno").locator("input").is_checked(), summary())
    person("zoe").locator("button").click()
    check("la lista de zoe también", ticked("[data-own='auth.ok']") and ticked("[data-own='movie.play']"))
    one("[data-same]").click()
    check("Same as everyone la quita", "own list" not in summary())
    one("summary:has-text('Message texts')").click()
    one("#tnWhich").select_option("movie.added")
    check("el texto editado también", one("#tnText").input_value() == "Estreno: {name}")

    for status, css in ((200, "tnGood"), (403, "tnBad")):
        answer["status"] = status
        one("#tnTest").click()
        pg.wait_for_selector(P + "#tnTest." + css, timeout=20000)
        pg.wait_for_selector(P + f"#tnTest:not(.{css})", timeout=4000)
        check(f"botón de prueba: {css} y vuelve a su color", True)

    check("se usa con teclado", one("[data-section=Server] summary input").evaluate("n => { n.focus(); return document.activeElement === n; }"))
    pg.set_viewport_size({"width": 390, "height": 800})
    section("Library").locator("summary b").click()
    check("sin desbordamiento horizontal en móvil", pg.evaluate("document.documentElement.scrollWidth <= innerWidth"))
    one("#tnGroups").evaluate("n => n.scrollIntoView()")
    pg.screenshot(path=OUT + "/movil.png")
    check("sin errores de JavaScript", not errors, errors[:5])
    b.close()
server.shutdown()
sys.exit(f"fallan: {failed}" if failed else 0)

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
import urllib.request

from playwright.sync_api import sync_playwright

BASE, OUT, FAKE = "http://127.0.0.1:8197", sys.argv[1], 8198
P = "#TelegramNotificationsPage "
answer = {"status": 200}


class FakeTelegram(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        self.rfile.read(int(self.headers["Content-Length"]))
        self.send_response(answer["status"])
        self.end_headers()
        self.wfile.write(b"{}")

    def log_message(self, *a):
        pass


def check(what, ok):
    print("OK   " if ok else "FALLA", what)
    if not ok:
        failed.append(what)


def session():
    head = {"Content-Type": "application/json", "Authorization": 'MediaBrowser Client="ui", Device="cli", DeviceId="ui", Version="1"'}
    body = json.dumps({"Username": "admin", "Pw": "admin-test"}).encode()
    with urllib.request.urlopen(urllib.request.Request(BASE + "/Users/AuthenticateByName", body, head), timeout=30) as r:
        auth = json.load(r)
    return {"Servers": [{"Id": auth["ServerId"], "ManualAddress": BASE, "LastConnectionMode": 2,
                         "UserId": auth["User"]["Id"], "AccessToken": auth["AccessToken"]}]}


failed = []
server = http.server.ThreadingHTTPServer(("0.0.0.0", FAKE), FakeTelegram)
threading.Thread(target=server.serve_forever, daemon=True).start()

with sync_playwright() as p:
    b = p.chromium.launch(executable_path=os.environ.get("CHROMIUM"))
    pg = b.new_page(viewport={"width": 1100, "height": 900})
    # sesión ya iniciada, como la guarda jellyfin-web: el formulario de entrada no es lo que se prueba
    pg.add_init_script(f"if (location.origin === '{BASE}') localStorage.setItem('jellyfin_credentials', {json.dumps(json.dumps(session()))});")
    errors = []
    # jellyfin-web deja sin capturar sus propias consultas canceladas al cambiar de página
    pg.on("pageerror", lambda e: None if "tanstack.query-core" in (e.stack or "") else errors.append(f"{e} {e.stack}"[:400]))

    def open_page():
        pg.evaluate("location.hash = '#/configurationpage?name=Telegram%20Notifications'")
        pg.wait_for_selector(P + "[data-event='movie.added']", state="attached", timeout=30000)
        pg.wait_for_function("document.querySelector('#TelegramNotificationsPage .taUserName').textContent !== ''")

    def load():
        pg.goto("about:blank")
        pg.goto(BASE + "/web/#/home")
        pg.wait_for_function("window.ApiClient && ApiClient.getCurrentUserId()", timeout=60000)
        open_page()

    def ticked(selector):
        return pg.locator(P + selector).evaluate("n => n.checked")

    def toggle(selector):
        pg.locator(P + selector).evaluate("n => n.click()")

    def value(selector):
        return pg.locator(P + selector).input_value()

    def choose(text):
        select = pg.locator(P + "#taUser")
        select.select_option(select.locator("option", has_text=text).get_attribute("value"))

    def save():
        with pg.expect_response(lambda r: "/Configuration" in r.url and r.request.method == "POST") as r:
            pg.locator(P + "button[type=submit]").click()
        return r.value.ok

    load()

    names = pg.locator(P + "#taUser option").all_inner_texts()
    check(f"usuarios en el desplegable: {names}", "admin" in names and any("importado" in n and "no longer" in n for n in names))
    order = pg.locator(P + "#taTopics > .taTopic").evaluate_all("l => l.map(n => n.querySelector('span').textContent)")
    check(f"avisos en orden alfabético ({len(order)})", order == sorted(order, key=str.lower) and len(order) == 23)
    check("subtipos de progreso: solo películas y episodios",
          pg.locator(P + ".taTopic:has([data-group='playback.progress']) .taSub [data-event]").count() == 2)
    check("URL pública cargada", value("[data-config=ServerDisplayUrl]") == "ver.ejemplo")
    choose("admin")
    check("configuración de admin", ticked("[data-group='item.added']") and value("[data-user=ChatId]") == "42")
    pg.screenshot(path=OUT + "/arriba.png")

    text = pg.locator(P + "[data-template='movie.added']")
    check("plantilla oculta al abrir", not text.is_visible())
    pg.locator(P + "[data-edit='movie.added']").click()
    check("Edit template la muestra", text.is_visible())
    text.fill("Estreno: {name} <b>{year}</b>")
    pg.locator(P + "[data-edit='movie.play']").click()
    check("plantilla guardada distinta de la de por defecto", value("[data-template='movie.play']").startswith("LEGACY"))
    pg.locator(P + "[data-reset='movie.play']").click()
    check("Reset template", value("[data-template='movie.play']").startswith("▶️"))
    pg.locator(P + "[data-group='item.added']").evaluate("n => n.scrollIntoView()")
    pg.screenshot(path=OUT + "/avisos.png")
    toggle("[data-event='auth.ok']")
    toggle("[data-group='playback.stop']")

    choose("importado")
    check("al cambiar de usuario se carga el suyo", value("[data-user=ChatId]") == "9" and not ticked("[data-event='movie.added']")
          and "&lt;3" in value("[data-template='session.started']") and not text.is_visible())
    pg.locator(P + "[data-user=ThreadId]").fill("77")
    pg.locator(P + "[data-config=ProxyPort]").fill("3128")
    check("guardar", save())

    load()
    choose("admin")
    check("lo de admin se guardó aunque se cambió de usuario antes de guardar",
          value("[data-template='movie.added']") == "Estreno: {name} <b>{year}</b>" and not ticked("[data-event='auth.ok']")
          and not ticked("[data-group='playback.stop']") and ticked("[data-event='movie.stop']"))
    check("la plantilla restablecida sigue la de por defecto", value("[data-template='movie.play']").startswith("▶️"))
    choose("importado")
    check("lo del otro usuario y lo global también", value("[data-user=ThreadId]") == "77" and value("[data-config=ProxyPort]") == "3128")

    for status, css in ((200, "taGood"), (403, "taBad")):
        answer["status"] = status
        pg.locator(P + "#taTest").click()
        pg.wait_for_selector(P + "#taTest." + css, timeout=20000)
        pg.locator(P + "#taTest").scroll_into_view_if_needed()
        pg.screenshot(path=f"{OUT}/prueba-{css}.png")
        pg.wait_for_selector(P + f"#taTest:not(.{css})", timeout=4000)
        check(f"botón de prueba: {css} y vuelve a su color", True)

    pg.set_viewport_size({"width": 390, "height": 800})
    pg.locator(P + "[data-group='item.added']").evaluate("n => n.scrollIntoView()")
    pg.screenshot(path=OUT + "/movil.png")
    check("sin desbordamiento horizontal en móvil", pg.evaluate("document.documentElement.scrollWidth <= innerWidth"))
    check(f"sin errores de JavaScript {errors[:5]}", not errors)
    b.close()
server.shutdown()
sys.exit(f"fallan: {failed}" if failed else 0)

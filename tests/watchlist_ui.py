#!/usr/bin/env python3
"""
Botón de «Mi lista» en la ficha y entrada en los ajustes del usuario, en jellyfin-web de verdad.
Usa el servidor DESECHABLE que deja tests/telegram_plugins_e2e.py (tiene Watchlist y una película con tráiler).

  python3 tests/watchlist_ui.py <carpeta_de_trabajo_del_e2e> <carpeta_para_capturas>     (docker, playwright y chromium)
"""
import json
import os
import subprocess
import sys

WORK, OUT = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.argv = [sys.argv[0], WORK, "-"]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import telegram_plugins_e2e as e  # noqa: E402
from playwright.sync_api import sync_playwright  # noqa: E402

t, check = e.t, e.check


def run():
    e.started("1")
    auth = e.login("ana")
    token = auth["AccessToken"]
    movie = t.call("GET", "/Items?Recursive=true&IncludeItemTypes=Movie&Fields=RemoteTrailers", token=token)[1]["Items"][0]
    check("la película de prueba tiene tráiler", bool(movie.get("RemoteTrailers")), movie)
    status = lambda: t.call("GET", "/Watchlist/Items/" + movie["Id"], token=token)[1]["InWatchlist"]  # noqa: E731
    stored = {"Servers": [{"Id": auth["ServerId"], "ManualAddress": t.BASE, "LastConnectionMode": 2,
                           "UserId": auth["User"]["Id"], "AccessToken": token}]}
    with sync_playwright() as p:
        b = p.chromium.launch(executable_path=os.environ.get("CHROMIUM"))
        pg = b.new_page(viewport={"width": 1100, "height": 800})
        errors = []
        pg.on("pageerror", lambda x: None if "tanstack.query-core" in (x.stack or "") else errors.append(f"{x} {x.stack}"[:300]))
        pg.add_init_script(f"localStorage.setItem('jellyfin_credentials', {json.dumps(json.dumps(stored))});")
        pg.goto(t.BASE + "/web/#/home")
        pg.wait_for_function("window.ApiClient && ApiClient.getCurrentUserId()", timeout=60000)

        pg.evaluate(f"location.hash = '#/details?id={movie['Id']}'")
        box = ".itemDetailPage:not(.hide) .mainDetailButtons "
        button = pg.locator(box + ".btnWatchlist")
        button.wait_for(timeout=30000)
        pg.wait_for_selector(box + ".btnPlayTrailer:not(.hide)", state="attached", timeout=15000)
        check("el marcador sale y el tráiler no", button.is_visible() and not pg.locator(box + ".btnPlayTrailer").is_visible())
        sizes = pg.evaluate("s => ['.btnWatchlist', '.btnPlaystate'].map(c => { const r = document.querySelector(s + c).getBoundingClientRect(); return [r.width, r.height, r.top]; })", box)
        check("mismo tamaño y altura que los demás", sizes[0] == sizes[1], sizes)
        check("empieza sin marcar", button.get_attribute("title") == "Añadir a mi lista" and not status())
        with pg.expect_response(lambda r: "/Watchlist/Items/" in r.url and r.request.method == "POST"):
            button.click()
        check("al pulsar se añade", button.get_attribute("aria-pressed") == "true" and status())
        pg.mouse.move(5, 5)
        pg.screenshot(path=OUT + "/ficha.png")
        with pg.expect_response(lambda r: "/Watchlist/Items/" in r.url and r.request.method == "DELETE"):
            button.click()
        check("y se quita", button.get_attribute("aria-pressed") == "false" and not status())

        pg.evaluate("location.hash = '#/mypreferencesmenu'")
        pg.wait_for_selector("[data-watchlist=menu]:visible", timeout=30000)
        rows = pg.evaluate("""() => { const me = [...document.querySelectorAll('[data-watchlist=menu]')].find(n => n.offsetParent);
            return [me, me.previousElementSibling].map(n => { const r = n.getBoundingClientRect(); return [r.left, r.width, r.height]; }); }""")
        check("la línea de «Mi lista» es como la de las demás", rows[0] == rows[1], rows)
        pg.screenshot(path=OUT + "/ajustes.png")
        check("sin errores de JavaScript", not errors, errors[:3])
        b.close()


def main():
    subprocess.run(["docker", "rm", "-f", t.NAME], capture_output=True)
    t.docker("run", "-d", "--name", t.NAME, "--cpus", "2", "--memory", "1500m", "--user", f"{os.getuid()}:{os.getgid()}",
             "-p", f"127.0.0.1:{t.PORT}:8096", "-v", f"{WORK}/config:/config", "-v", f"{WORK}/cache:/cache", "-v", f"{WORK}/media:/media",
             "jellyfin/jellyfin:12.2")
    try:
        run()
    finally:
        subprocess.run(["docker", "rm", "-f", t.NAME], capture_output=True)
    sys.exit(f"fallan: {e.failed}" if e.failed else 0)


main()

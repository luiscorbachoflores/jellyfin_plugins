// Pantalla #/wrapped y anuncio en la portada de jellyfin-web. El diseño vive en stage.html y promo.html; aquí solo se
// conectan con la sesión. La experiencia va en un iframe para que ni el tema de Jellyfin ni ella se pisen.
(function () {
    'use strict';

    if (window.__wrappedPlugin) { return; }
    window.__wrappedPlugin = true;

    var LABEL = 'Mis créditos finales';
    var TICKET_PATH = 'M20 12c0-1.1.9-2 2-2V6c0-1.1-.9-2-2-2H4c-1.1 0-2 .9-2 2v4c1.1 0 2 .9 2 2s-.9 2-2 2v4c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2v-4c-1.1 0-2-.9-2-2zm-7 5.5h-2v-2h2v2zm0-4.5h-2v-2h2v2zm0-4.5h-2v-2h2v2z';

    var status = null, statusFor = null, promoHtml = null, stage = null, cameFrom = '#/home', scheduled = false;

    function client() { return window.ApiClient || null; }
    function token() { var c = client(); return c && c.accessToken ? c.accessToken() : null; }
    function userId() { var c = client(); return c && c.getCurrentUserId ? c.getCurrentUserId() : ''; }
    function base() { return client().serverAddress(); }

    function request(method, path, text) {
        return fetch(base() + path, { method: method, headers: { Authorization: 'MediaBrowser Token="' + token() + '"' } }).then(function (r) {
            if (!r.ok) { var e = new Error('HTTP ' + r.status); e.status = r.status; throw e; }
            return r.status === 204 ? null : text ? r.text() : r.json();
        });
    }

    function onRoute() { return /^#!?\/wrapped(\?|$)/i.test(window.location.hash); }
    function onHome() { return /^#!?\/home(\.html)?(\?|$)/i.test(window.location.hash); }

    // ---------------------------------------------------------------- la experiencia

    var COLORS = ['accent', 'second', 'dark', 'light'];
    function server(look) {
        var colors = {};
        COLORS.forEach(function (n, i) { colors[n] = /^#[0-9a-f]{6}$/i.test(look.Colors[i]) ? look.Colors[i] : null; });
        return { name: look.Server, logo: look.Logo || null, colors: colors };
    }

    // Jellyfin no manda los campos vacíos; el diseño los espera como null.
    function forStage(d) {
        function one(t) {
            return { name: t.Name, year: t.Year || null, episodes: t.Episodes || null, poster: t.HasPoster ? base() + '/Items/' + t.Id + '/Images/Primary?fillHeight=720&quality=88' : null };
        }
        function titles(list) { return list.map(one); }
        return { texts: d.Look.Texts, server: server(d.Look), title: d.Title, year: d.Year, user: d.User, rank: d.Rank || null, 
            movies: { count: d.Movies.Count, top: titles(d.Movies.Top), missed: titles(d.Movies.Missed) },
            series: { count: d.Series.Count, top: titles(d.Series.Top), forYou: titles(d.Series.ForYou) },
            day: d.Day ? { date: d.Day.Date, hours: d.Day.Hours, titles: titles(d.Day.Titles) } : null };
    }

    function message(box, text) {
        box.innerHTML = '<div style="margin:auto;text-align:center;font-size:1.2em;padding:2em"><p></p><button type="button" style="font:inherit;font-weight:700;border:0;padding:.8em 1.4em;background:#DF563F;color:#14110F;cursor:pointer">Volver al inicio</button></div>';
        box.querySelector('p').textContent = text;
        box.querySelector('button').addEventListener('click', leave);
    }

    // ---------------------------------------------------------------- espera: el cubo se va llenando

    var LOADER_CSS = '#wrappedStage .wrLoad{position:absolute;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:1.6em;'
        + 'background:var(--dark);color:var(--light);font:700 1.05em/1.3 system-ui,sans-serif;transition:opacity .35s ease;z-index:2}'
        + '#wrappedStage .wrLoad.wrGone{opacity:0;pointer-events:none}'
        + '#wrappedStage .wrBucket{position:relative;width:112px;height:152px}'
        + '#wrappedStage .wrBucket svg{position:absolute;display:block;overflow:visible}'
        + '#wrappedStage .wrCloud{left:0;top:0;width:100%;height:36%;transform-origin:50% 100%;animation:wrFill 2.6s cubic-bezier(.5,0,.3,1) infinite}'
        + '#wrappedStage .wrHalfL{left:0;bottom:0;width:50%;height:64%}#wrappedStage .wrHalfR{right:0;bottom:0;width:50%;height:64%}'
        + '#wrappedStage .wrKernel{width:16px;height:16px;left:calc(50% - 8px + var(--x));top:30%;opacity:0;animation:wrPop 1.3s cubic-bezier(.2,.7,.3,1) infinite;animation-delay:var(--d)}'
        + '@keyframes wrFill{0%{transform:scaleY(.12)}70%,85%{transform:scaleY(1)}100%{transform:scaleY(.12)}}'
        + '@keyframes wrPop{0%{opacity:0;transform:translate(0,0) scale(.4)}15%{opacity:1}55%{transform:translate(var(--x),-74px) scale(1)}100%{opacity:0;transform:translate(calc(var(--x) * 1.6),-20px) scale(.8)}}'
        + '@media (prefers-reduced-motion:reduce){#wrappedStage .wrCloud,#wrappedStage .wrKernel{animation:none}#wrappedStage .wrKernel{display:none}}';

    function loader(box) {
        if (!document.getElementById('wrappedLoaderCss')) {
            var css = document.createElement('style');
            css.id = 'wrappedLoaderCss';
            css.textContent = LOADER_CSS;
            document.head.appendChild(css);
        }
        var look = status && status.Look, colors = look ? server(look).colors : {};
        ['accent', 'second', 'dark', 'light'].forEach(function (n, i) { box.style.setProperty('--' + n, colors[n] || ['#DF563F', '#E9CA57', '#14110F', '#EFE6D8'][i]); });
        var wait = document.createElement('div');
        wait.className = 'wrLoad';
        wait.setAttribute('role', 'status');
        var bucket = document.createElement('div');
        bucket.className = 'wrBucket';
        bucket.setAttribute('aria-hidden', 'true');
        var text = document.createElement('p');
        text.style.margin = '0';
        text.textContent = (look && look.Texts['carga.texto']) || 'Llenando el cubo de palomitas…';
        wait.appendChild(bucket);
        wait.appendChild(text);
        box.appendChild(wait);
        loadArt().then(function () {
            var art = window.WRAPPED_ART || {}, html = '';
            [[-34, 0], [18, .35], [-8, .7], [30, 1], [-22, 1.15]].forEach(function (k) {
                if (art.kernel) { html += art.kernel(null, 'wrKernel').replace('<svg', '<svg style="--x:' + k[0] + 'px;--d:' + k[1] + 's"'); }
            });
            if (art.cloud) { html += art.cloud(null, 'wrCloud'); }
            if (art.halfLeft) { html += art.halfLeft(null, 'wrHalfL') + art.halfRight(null, 'wrHalfR'); }
            bucket.innerHTML = html;
        }, function () { /* sin dibujos queda el texto */ });
        return wait;
    }

    // Se pide al ver el anuncio: el servidor calcula una vez y lo guarda un rato, así al entrar ya está.
    var warmed = false;
    function warm() {
        if (warmed) { return; }
        warmed = true;
        request('GET', '/Wrapped/Me').catch(function () { /* solo era para adelantar */ });
    }

    function openStage() {
        if (stage) { return; }
        var box = stage = document.createElement('div');
        box.id = 'wrappedStage';
        box.setAttribute('role', 'dialog');
        box.setAttribute('aria-label', 'Resumen del año');
        box.style.cssText = 'position:fixed;inset:0;z-index:100000;background:#14110F;color:#EFE6D8;display:flex';
        document.body.appendChild(box);
        document.documentElement.style.overflow = 'hidden';
        var wait = loader(box);
        Promise.all([request('GET', '/Wrapped/Me'), request('GET', '/Wrapped/Stage', true), request('GET', '/Wrapped/Art', true)]).then(function (r) {
            if (stage !== box) { return; }
            var frame = document.createElement('iframe');
            frame.title = r[0].Title;
            frame.style.cssText = 'border:0;width:100%;height:100%';
            var data = JSON.stringify(forStage(r[0])).replace(/</g, '\\u003c');
            // función como reemplazo: un título con «$&» no debe interpretarse
            frame.srcdoc = r[1].replace('<head>', function () { return '<head><script>window.WRAPPED=' + data + ';<\/script><script>' + r[2] + '<\/script>'; });
            frame.addEventListener('load', function () {
                try { frame.contentWindow.focus(); } catch (e) { /* sin foco sigue el ratón */ }
                wait.classList.add('wrGone');
                setTimeout(function () { if (wait.parentNode) { wait.parentNode.removeChild(wait); } }, 400);
            });
            box.appendChild(frame);
            request('POST', '/Wrapped/Opened').catch(function () { /* el aviso no puede estropear la visita */ });
        }).catch(function (e) {
            if (stage === box) { if (wait.parentNode) { wait.parentNode.removeChild(wait); } message(box, e.status === 404 ? 'El resumen de este año todavía no ha llegado.' : 'No se pudo cargar tu resumen. Prueba en un rato.'); }
        });
    }

    function closeStage() {
        if (!stage) { return; }
        stage.parentNode.removeChild(stage);
        stage = null;
        document.documentElement.style.overflow = '';
    }

    function leave() { window.location.hash = cameFrom; }

    window.addEventListener('message', function (e) {
        var frame = stage && stage.querySelector('iframe');
        if (frame && e.source === frame.contentWindow && e.data && e.data.type === 'wrapped:close') { leave(); }
    });
    document.addEventListener('keydown', function (e) { if (stage && e.key === 'Escape') { leave(); } });

    // ---------------------------------------------------------------- el anuncio

    function loadArt() {
        return new Promise(function (resolve, reject) {
            if (window.WRAPPED_ART) { resolve(); return; }
            var s = document.createElement('script');
            s.src = base() + '/Wrapped/Art';
            s.onload = resolve;
            s.onerror = reject;
            document.head.appendChild(s);
        });
    }

    // El anuncio trae su propio pintado (colores, frases y dibujos) en un <script type="text/plain">: se carga una vez.
    function dress(promo) {
        var code = promo.querySelector('#wrapped-promo-js');
        if (code) {
            if (!window.__wrappedDress) {
                var run = document.createElement('script');
                run.textContent = code.textContent;
                document.head.appendChild(run);
            }
            code.parentNode.removeChild(code);
        }
        if (!window.__wrappedDress) { return; }
        window.__wrappedDress(promo, { user: status.User, title: status.Title, year: status.Year, texts: status.Look.Texts, server: server(status.Look) }, window.WRAPPED_ART || {});
    }

    function hiddenKey() { return 'wrappedPromoHidden-' + userId() + '-' + status.Year; }

    function syncPromo() {
        var current = document.getElementById('wrapped-promo');
        var page = document.querySelector('#indexPage:not(.hide), .homePage:not(.hide)');
        if (!onHome() || !status || !status.Enabled || !page || localStorage.getItem(hiddenKey())) {
            if (current) { current.parentNode.removeChild(current); }
            return;
        }
        if (current && page.contains(current)) { return; }
        if (current) { current.parentNode.removeChild(current); }
        if (promoHtml === null) {
            promoHtml = '';
            Promise.all([request('GET', '/Wrapped/Promo', true), loadArt()]).then(function (r) { promoHtml = r[0]; schedule(); }, function () { promoHtml = null; });
        }
        if (!promoHtml) { return; }
        var holder = document.createElement('template');
        holder.innerHTML = promoHtml;
        var promo = holder.content.querySelector('#wrapped-promo');
        dress(promo);
        Array.prototype.forEach.call(promo.querySelectorAll('[data-open]'), function (n) {
            n.addEventListener('click', function (e) { e.preventDefault(); window.location.hash = '#/wrapped'; });
        });
        Array.prototype.forEach.call(promo.querySelectorAll('[data-hide]'), function (n) {
            n.addEventListener('click', function (e) { e.preventDefault(); localStorage.setItem(hiddenKey(), '1'); syncPromo(); });
        });
        page.insertBefore(promo, page.firstChild);
        warm();
    }

    // ---------------------------------------------------------------- entrada en el menú del usuario

    function setLabel(node) {
        var walker = document.createTreeWalker(node, NodeFilter.SHOW_TEXT, null), texts = [], done = false;
        while (walker.nextNode()) { texts.push(walker.currentNode); }
        texts.forEach(function (n) {
            if (!n.nodeValue.trim() || n.parentNode.closest('.material-icons,svg')) { return; }
            n.nodeValue = done ? '' : LABEL;
            done = true;
        });
        return done;
    }

    function menuEntry(anchor) {
        var parent = anchor.parentNode;
        if (parent.querySelector(':scope > [data-wrapped]')) { return; }
        var node = document.createElement(anchor.tagName);
        node.className = anchor.className;
        node.innerHTML = anchor.innerHTML;
        Array.prototype.forEach.call(node.querySelectorAll('[id]'), function (n) { n.removeAttribute('id'); });
        ['role', 'tabindex', 'style'].forEach(function (a) { if (anchor.hasAttribute(a)) { node.setAttribute(a, anchor.getAttribute(a)); } });
        node.setAttribute('data-wrapped', 'menu');
        node.setAttribute('href', '#/wrapped');
        var svg = node.querySelector('svg'), icon = node.querySelector('.material-icons');
        if (svg) { svg.removeAttribute('data-testid'); svg.setAttribute('viewBox', '0 0 24 24'); svg.innerHTML = '<path d="' + TICKET_PATH + '"></path>'; }
        if (icon) {
            icon.className = Array.prototype.filter.call(icon.classList, function (c) { return c === 'material-icons' || c.indexOf('listItemIcon') === 0; }).concat('local_activity').join(' ');
            if (icon.textContent.trim()) { icon.textContent = 'local_activity'; }
        }
        if (!setLabel(node)) { return; }
        node.addEventListener('click', function (e) {
            e.preventDefault();
            e.stopPropagation();
            var root = document.getElementById('app-user-menu'), backdrop = root && root.querySelector('[aria-hidden="true"]');
            if (backdrop) { backdrop.click(); }
            window.location.hash = '#/wrapped';
        });
        // detrás de «Mi lista» y «Mi diario», que se colocan pegadas a su ancla
        var after = anchor;
        while (after.nextElementSibling && (after.nextElementSibling.hasAttribute('data-watchlist') || after.nextElementSibling.hasAttribute('data-diary'))) { after = after.nextElementSibling; }
        parent.insertBefore(node, after.nextSibling);
    }

    function syncMenu() {
        if (!status || !status.Enabled) { return; }
        var modern = document.querySelector('#app-user-menu a[href*="mypreferencesmenu"]');
        if (modern) { menuEntry(modern); }
        Array.prototype.forEach.call(document.querySelectorAll('a.lnkUserProfile'), function (a) { if (!a.closest('.hide')) { menuEntry(a); } });
    }

    // ---------------------------------------------------------------- arranque

    function sync() {
        scheduled = false;
        if (!token() || !userId()) { closeStage(); return; }
        if (statusFor !== token()) {
            var asked = statusFor = token();
            status = null;
            request('GET', '/Wrapped/Status').then(function (s) { if (statusFor === asked) { status = s; schedule(); } }, function () { /* sin estado no hay anuncio */ });
        }
        if (onRoute()) { openStage(); } else { closeStage(); }
        syncPromo();
        syncMenu();
    }

    function schedule() {
        if (!scheduled) { scheduled = true; window.requestAnimationFrame(sync); }
    }

    window.addEventListener('hashchange', function (e) {
        var old = (e.oldURL || '').split('#')[1] || '';
        if (onRoute() && old && !/^!?\/(wrapped|login|selectserver)/i.test(old)) { cameFrom = '#' + old; }
        schedule();
    });

    function start() {
        new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
        schedule();
    }
    if (document.body) { start(); } else { document.addEventListener('DOMContentLoaded', start); }
})();

(function () {
  'use strict';

  if (window.WRAPPED_ART) return;

  var clipSeq = 0;

  function esc(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  // Classic striped cinema popcorn bucket — left half (viewBox 0 0 170 320)
  var PATH_LEFT =
    'M 8 6 L 163 6 Q 167 6 167 10 L 167 30 Q 167 34 163 34 L 12 34 Q 8 34 7.4 30 L 4.5 10 Q 4 6 8 6 Z ' +
    'M 10 44 L 46 44 L 72 316 L 48 316 Q 44 316 43.5 312 Z ' +
    'M 68 44 L 106 44 L 120 316 L 90 316 Z ' +
    'M 128 44 L 163 44 Q 167 44 167 48 L 168 312 Q 168 316 164 316 L 138 316 Z';

  // Exact symmetric mirror — right half (viewBox 0 0 170 320)
  var PATH_RIGHT =
    'M 7 6 L 162 6 Q 166 6 165.5 10 L 162.6 30 Q 162 34 158 34 L 7 34 Q 3 34 3 30 L 3 10 Q 3 6 7 6 Z ' +
    'M 7 44 L 42 44 L 32 316 L 6 316 Q 2 316 2 312 L 3 48 Q 3 44 7 44 Z ' +
    'M 64 44 L 102 44 L 80 316 L 50 316 Z ' +
    'M 124 44 L 160 44 L 126.5 312 Q 126 316 122 316 L 98 316 Z';

  function halfLeft(fill, cls) {
    var f = esc(fill || 'var(--accent, #DF563F)');
    var c = cls ? ' class="' + esc(cls) + '"' : '';
    return '<svg' + c + ' xmlns="http://www.w3.org/2000/svg" viewBox="0 0 170 320" aria-hidden="true" focusable="false">' +
      '<path fill="' + f + '" d="' + PATH_LEFT + '"/>' +
      '</svg>';
  }

  function halfRight(fill, cls) {
    var f = esc(fill || 'var(--accent, #DF563F)');
    var c = cls ? ' class="' + esc(cls) + '"' : '';
    return '<svg' + c + ' xmlns="http://www.w3.org/2000/svg" viewBox="0 0 170 320" aria-hidden="true" focusable="false">' +
      '<path fill="' + f + '" d="' + PATH_RIGHT + '"/>' +
      '</svg>';
  }

  function bucket(fill, cls) {
    var f = esc(fill || 'var(--accent, #DF563F)');
    var c = cls ? ' class="' + esc(cls) + '"' : '';
    return '<svg' + c + ' xmlns="http://www.w3.org/2000/svg" viewBox="0 0 360 320" aria-hidden="true" focusable="false">' +
      '<path fill="' + f + '" d="' + PATH_LEFT + '"/>' +
      '<path fill="' + f + '" transform="translate(190 0)" d="' + PATH_RIGHT + '"/>' +
      '</svg>';
  }

  function cloud(fill, cls) {
    var f = esc(fill || 'var(--second, #E9CA57)');
    var c = cls ? ' class="' + esc(cls) + '"' : '';
    var cid = 'wa-cloud-clip-' + (++clipSeq);
    return '<svg' + c + ' xmlns="http://www.w3.org/2000/svg" viewBox="0 0 360 156" aria-hidden="true" focusable="false">' +
      '<defs><clipPath id="' + cid + '"><rect x="0" y="0" width="360" height="154" rx="6"/></clipPath></defs>' +
      '<g clip-path="url(#' + cid + ')" fill="' + f + '">' +
        '<circle cx="28" cy="144" r="24"/>' +
        '<circle cx="68" cy="112" r="42"/>' +
        '<circle cx="112" cy="74" r="44"/>' +
        '<circle cx="212" cy="76" r="74"/>' +
        '<circle cx="148" cy="114" r="26"/>' +
        '<rect x="60" y="95" width="240" height="60"/>' +
        '<circle cx="268" cy="96" r="46"/>' +
        '<circle cx="306" cy="126" r="28"/>' +
        '<circle cx="332" cy="146" r="22"/>' +
        '<rect x="28" y="128" width="304" height="26"/>' +
      '</g>' +
      '</svg>';
  }

  function kernel(fill, cls) {
    var f = esc(fill || 'var(--second, #E9CA57)');
    var c = cls ? ' class="' + esc(cls) + '"' : '';
    return '<svg' + c + ' xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 60" aria-hidden="true" focusable="false">' +
      '<g fill="' + f + '">' +
        '<circle cx="24" cy="24" r="14"/>' +
        '<circle cx="38" cy="28" r="12"/>' +
        '<circle cx="28" cy="39" r="13"/>' +
        '<circle cx="17" cy="36" r="10"/>' +
      '</g>' +
      '</svg>';
  }

  function logo(cls, opts) {
    var o = opts || {};
    var srv = o.server || (window.WRAPPED && window.WRAPPED.server) || {};
    var name = String(srv.name || '').trim();
    var aria = o.ariaLabel != null ? String(o.ariaLabel).trim() : name;
    var extraCls = cls ? esc(cls) + ' ' : '';

    if (srv.logo) {
      return '<img class="' + extraCls + 'wa-logo-img" src="' + esc(srv.logo) + '" alt="' + esc(aria || name) + '">';
    }
    if (!name) return '';

    var lenAttr = name.length > 26 ? ' data-len="xl"' : (name.length > 16 ? ' data-len="lg"' : '');
    var ariaAttr = aria ? ' role="img" aria-label="' + esc(aria) + '"' : '';
    return '<span class="' + extraCls + 'wa-logo-wordmark"' + lenAttr + ariaAttr + '>' +
      '<span class="wa-logo-mark" aria-hidden="true"><span></span><span></span></span>' +
      '<span class="wa-logo-name">' + esc(name) + '</span>' +
      '</span>';
  }


  // Icono completo de una pieza: nube y cubo juntos, para usarlo quieto (anuncio de la portada).
  function icon(fill, cls) {
    var c = cls ? ' class="' + esc(cls) + '"' : '';
    return '<svg' + c + ' xmlns="http://www.w3.org/2000/svg" viewBox="0 0 360 490" aria-hidden="true" focusable="false" shape-rendering="geometricPrecision">' +
      '<svg x="0" y="0" width="360" height="157" viewBox="0 0 360 156" preserveAspectRatio="none">' + cloud(null).replace(/^<svg[^>]*>/, '').replace(/<\/svg>$/, '') + '</svg>' +
      '<svg x="0" y="170" width="360" height="320" viewBox="0 0 360 320">' + bucket(null).replace(/^<svg[^>]*>/, '').replace(/<\/svg>$/, '') + '</svg>' +
      '</svg>';
  }

  window.WRAPPED_ART = {
    halfLeft: halfLeft,
    halfRight: halfRight,
    bucket: bucket,
    cloud: cloud,
    kernel: kernel,
    logo: logo,
    icon: icon
  };
})();

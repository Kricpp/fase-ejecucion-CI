'use strict';

/* =========================================================
   ErrorProtect — Instrumento de evaluación de la protección
   contra errores de usuario (ISO/IEC 25023 §8.5.4 · SHERPA)
   SPA vanilla, sin dependencias.
   ========================================================= */

const $ = (sel, el = document) => el.querySelector(sel);
const $$ = (sel, el = document) => [...el.querySelectorAll(sel)];
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const view = $('#view');

/* =========================================================
   Íconos (SVG inline, trazo estilo "feather")
   ========================================================= */

const ICONS = {
  shield: '<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/><path d="M9 12l2 2 4-4"/>',
  list: '<path d="M9 6h11M9 12h11M9 18h11"/><rect x="3" y="4.5" width="3" height="3" rx=".5"/><rect x="3" y="10.5" width="3" height="3" rx=".5"/><rect x="3" y="16.5" width="3" height="3" rx=".5"/>',
  chart: '<path d="M3 3v18h18"/><path d="M8 17V11M13 17V7M18 17v-4"/>',
  gear: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>',
  moon: '<path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/>',
  sun: '<circle cx="12" cy="12" r="5"/><path d="M12 1v2M12 21v2M4.22 4.22l1.42 1.42M18.36 18.36l1.42 1.42M1 12h2M21 12h2M4.22 19.78l1.42-1.42M18.36 5.64l1.42-1.42"/>',
  info: '<circle cx="12" cy="12" r="10"/><path d="M12 16v-4M12 8h.01"/>',
  help: '<circle cx="12" cy="12" r="10"/><path d="M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3M12 17h.01"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  edit: '<path d="M12 20h9"/><path d="M16.5 3.5a2.121 2.121 0 0 1 3 3L7 19l-4 1 1-4L16.5 3.5z"/>',
  trash: '<path d="M3 6h18M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6M10 11v6M14 11v6M9 6V4a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/>',
  upload: '<path d="M16 16l-4-4-4 4M12 12v9"/><path d="M20.39 18.39A5 5 0 0 0 18 9h-1.26A8 8 0 1 0 3 16.3"/>',
  sparkle: '<path d="M12 3l1.9 5.8L20 10l-6.1 1.2L12 17l-1.9-5.8L4 10l6.1-1.2z"/><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z"/>',
  file: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6M8 13h8M8 17h5"/>',
  menu: '<path d="M3 12h18M3 6h18M3 18h18"/>',
  x: '<path d="M18 6L6 18M6 6l12 12"/>',
  check: '<path d="M20 6L9 17l-5-5"/>',
  checkCircle: '<path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><path d="M22 4L12 14.01l-3-3"/>',
  left: '<path d="M15 18l-6-6 6-6"/>',
  right: '<path d="M9 18l6-6-6-6"/>',
  print: '<path d="M6 9V2h12v7"/><path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2"/><path d="M6 14h12v8H6z"/>',
  download: '<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><path d="M7 10l5 5 5-5M12 15V3"/>',
  alert: '<path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z"/><path d="M12 9v4M12 17h.01"/>',
  clipboard: '<path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><rect x="8" y="2" width="8" height="4" rx="1"/><path d="M9 12h6M9 16h4"/>',
  message: '<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>',
  search: '<circle cx="11" cy="11" r="8"/><path d="M21 21l-4.35-4.35"/>',
  user: '<path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
  calendar: '<rect x="3" y="4" width="18" height="18" rx="2"/><path d="M16 2v4M8 2v4M3 10h18"/>',
  tag: '<path d="M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z"/><path d="M7 7h.01"/>',
  calc: '<rect x="4" y="2" width="16" height="20" rx="2"/><path d="M8 6h8M8 10h.01M12 10h.01M16 10h.01M8 14h.01M12 14h.01M16 14h.01M8 18h.01M12 18h4"/>',
  link: '<path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"/>',
  server: '<rect x="2" y="2" width="20" height="8" rx="2"/><rect x="2" y="14" width="20" height="8" rx="2"/><path d="M6 6h.01M6 18h.01"/>',
  sliders: '<path d="M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6"/>',
  refresh: '<path d="M23 4v6h-6M1 20v-6h6"/><path d="M3.51 9a9 9 0 0 1 14.85-3.36L23 10M1 14l4.64 4.36A9 9 0 0 0 20.49 15"/>',
};
const icon = (name, cls = '') =>
  `<svg class="ic ${cls}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONS[name] || ''}</svg>`;

/* =========================================================
   Catálogos del dominio
   ========================================================= */

const FAMILIAS = {
  A: { nombre: 'Acción', cls: 'b-purple' },
  C: { nombre: 'Comprobación', cls: 'b-cyan' },
  R: { nombre: 'Recuperación', cls: 'b-orange' },
  S: { nombre: 'Selección', cls: 'b-green' },
  T: { nombre: 'Transferencia', cls: 'b-blue' },
  X: { nombre: 'Extraordinario', cls: 'b-red' },
};
const SHERPA = {
  A1: 'Acción sobre el objeto equivocado', A2: 'Operación incorrecta', A3: 'Acción fuera de secuencia', A4: 'Acción a destiempo', A5: 'Acción omitida',
  C1: 'Comprobación omitida', C2: 'Comprobación incompleta', C3: 'Comprobación en momento incorrecto',
  R1: 'Información no obtenida', R2: 'Información incorrecta obtenida',
  S1: 'Selección omitida', S2: 'Selección incorrecta',
  T1: 'Información no comunicada', T2: 'Información comunicada incorrectamente',
  X1: 'Paso no ejecutado', X2: 'Paso fuera de la tarea',
};
const MECANISMOS = {
  skill: { label: 'Skill', tip: 'Basado en habilidad (Rasmussen): acciones rutinarias y automáticas; errores típicos de desliz o lapsus.' },
  rule: { label: 'Rule', tip: 'Basado en reglas: aplicación de procedimientos conocidos; errores por aplicar la regla equivocada.' },
  knowledge: { label: 'Knowledge', tip: 'Basado en conocimiento: situaciones nuevas que exigen razonar; errores por modelo mental incorrecto.' },
};
const NIVELES = ['Baja', 'Media', 'Alta'];
const MATRIZ_CRIT = [
  ['Baja', 'Baja', 'Media'],
  ['Baja', 'Media', 'Alta'],
  ['Media', 'Alta', 'Alta'],
];
const PREGUNTAS = [
  { k: 'q1', n: 'Q1', t: '¿Puede causar mal funcionamiento?', tip: 'Si el error ocurre, ¿puede provocar que el sistema funcione mal o produzca un resultado incorrecto? Define B₁ de UEp-1-G.' },
  { k: 'q2', n: 'Q2', parent: 'q1', t: '¿Existe protección?', tip: 'El sistema previene o evita el error: validaciones, confirmaciones, opciones deshabilitadas, restricciones… Define A₁ de UEp-1-G. Solo aplica si Q1 = Sí.' },
  { k: 'q3', n: 'Q3', t: '¿Es error de ingreso y el sistema lo detecta?', tip: 'Error en datos de entrada que el sistema identifica e informa al usuario. Define B₂ de UEp-2-S.' },
  { k: 'q4', n: 'Q4', parent: 'q3', t: '¿Sugiere el valor correcto?', tip: 'Al detectar el error de ingreso, el sistema propone o indica el valor válido. Define A₂ de UEp-2-S. Solo aplica si Q3 = Sí.' },
  { k: 'q5', n: 'Q5', t: '¿Puede ocurrir en operación normal?', tip: 'El error puede presentarse durante el uso habitual (incluye errores derivados de una cadena). Define B₃ de UEp-3-S.' },
  { k: 'q6', n: 'Q6', parent: 'q5', t: '¿Existe mecanismo de recuperación?', tip: 'Deshacer, cancelar, editar, restaurar, volver atrás… Define A₃ de UEp-3-S. Solo aplica si Q5 = Sí.' },
];
const ESTADOS = {
  en_progreso: { label: 'En progreso', cls: 'b-orange' },
  fase_a: { label: 'Fase A', cls: 'b-purple' },
  fase_b: { label: 'Fase B', cls: 'b-cyan' },
  completada: { label: 'Completada', cls: 'b-green' },
};
const NIVEL_CLS = { Bajo: 'b-red', Medio: 'b-orange', Alto: 'b-cyan', 'Muy alto': 'b-green' };
const CRIT_CLS = { Baja: 'b-green', Media: 'b-orange', Alta: 'b-red' };
const FASES = { documento: 'Fase A · Documento', matriz: 'Revisión de matriz', 'fase-b': 'Fase B', resultados: 'Resultados' };

/* =========================================================
   API
   ========================================================= */

async function http(method, url, body) {
  const opts = { method, headers: {} };
  if (body instanceof FormData) opts.body = body;
  else if (body !== undefined) {
    opts.headers['Content-Type'] = 'application/json';
    opts.body = JSON.stringify(body);
  }
  let res;
  try { res = await fetch(url, opts); }
  catch { throw new Error('No se pudo conectar con el servidor. ¿Está en ejecución?'); }
  if (res.status === 204) return null;
  const text = await res.text();
  let data = null;
  try { data = text ? JSON.parse(text) : null; } catch { data = text; }
  if (!res.ok) {
    const err = new Error((data && (data.error || data.detail || data.title)) || `Error HTTP ${res.status}`);
    err.status = res.status;
    err.tipo = data && data.tipo;
    throw err;
  }
  return data;
}

const API = {
  listar: () => http('GET', '/api/evaluaciones'),
  crear: (dto) => http('POST', '/api/evaluaciones', dto),
  obtener: (id) => http('GET', `/api/evaluaciones/${id}`),
  eliminar: (id) => http('DELETE', `/api/evaluaciones/${id}`),
  estado: (id, estado) => http('PUT', `/api/evaluaciones/${id}/estado`, { estado }),
  generar: (id, fd) => http('POST', `/api/evaluaciones/${id}/generar`, fd),
  guardarPaso: (id, p) => http('PUT', `/api/evaluaciones/${id}/pasos/${p.id}`, p),
  eliminarPaso: (id, pid, conErrores) => http('DELETE', `/api/evaluaciones/${id}/pasos/${pid}?conErrores=${!!conErrores}`),
  guardarError: (id, e) => http('PUT', `/api/evaluaciones/${id}/errores/${e.id}`, e),
  eliminarError: (id, eid) => http('DELETE', `/api/evaluaciones/${id}/errores/${eid}`),
  crearPaso: (id, p) => http('POST', `/api/evaluaciones/${id}/pasos`, p),
  crearError: (id, e, errorId) => http('POST', `/api/evaluaciones/${id}/errores${errorId ? `?errorId=${encodeURIComponent(errorId)}` : ''}`, e),
  calcular: (id) => http('POST', `/api/evaluaciones/${id}/calcular`),
  reporte: (id) => http('GET', `/api/evaluaciones/${id}/reporte`),
  promptDefault: () => http('GET', '/api/prompt-default'),
};

/* =========================================================
   Utilidades
   ========================================================= */

const store = {
  get(k) { try { return localStorage.getItem(k); } catch { return null; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch { /* almacenamiento no disponible */ } },
  del(k) { try { localStorage.removeItem(k); } catch { /* almacenamiento no disponible */ } },
};

const fmtFecha = (d) => new Date(d).toLocaleDateString('es-PE', { day: '2-digit', month: 'short', year: 'numeric' });
const fmtFechaHora = (d) => new Date(d).toLocaleString('es-PE', { dateStyle: 'medium', timeStyle: 'short' });
const fmtNum = (v) => (v === null || v === undefined ? 'N/A' : Number(v).toFixed(2));
const fmtPct = (v) => (v === null || v === undefined ? '' : `${Math.round(v * 100)}%`);
const go = (hash) => { location.hash = hash; };

const sherpaBadge = (code) => {
  const c = String(code || '').toUpperCase();
  const fam = FAMILIAS[c[0]];
  const tip = fam ? `${c} · ${fam.nombre} — ${SHERPA[c] || 'código no estándar'}` : 'Código SHERPA no reconocido';
  return `<span class="badge badge-code ${fam ? fam.cls : 'b-grey'}" data-tip="${esc(tip)}">${esc(c || '—')}</span>`;
};
const mecBadge = (m) => {
  const info = MECANISMOS[m];
  return `<span class="badge ${info ? `badge-${m}` : 'b-grey'}" data-tip="${esc(info ? info.tip : 'Mecanismo psicológico no válido (skill/rule/knowledge)')}">${esc(info ? info.label : m || '—')}</span>`;
};
const estadoBadge = (e) => {
  const s = ESTADOS[e] || { label: e, cls: 'b-grey' };
  return `<span class="badge ${s.cls}"><span class="dot"></span>${esc(s.label)}</span>`;
};
const nivelBadge = (n, extra = '') => (n ? `<span class="badge ${NIVEL_CLS[n] || 'b-grey'} ${extra}">${esc(n)}</span>` : '');
const critBadge = (c, extra = '') => (c ? `<span class="badge ${CRIT_CLS[c] || 'b-grey'} ${extra}">${esc(c)}</span>` : '<span class="na">—</span>');
const siNo = (v) => (v === true ? '<span class="yes">Sí</span>' : v === false ? '<span class="no">No</span>' : '<span class="na">N/A</span>');

function criticidad(p, s) {
  const i = NIVELES.indexOf(p), j = NIVELES.indexOf(s);
  return i < 0 || j < 0 ? null : MATRIZ_CRIT[i][j];
}
const sinProteccion = (e) => (e.q1 === true && e.q2 === false) || (e.q5 === true && e.q6 === false);
function normalizar(e) {
  if (e.q1 !== true) e.q2 = null;
  if (e.q3 !== true) e.q4 = null;
  if (e.q5 !== true) e.q6 = null;
  if (sinProteccion(e)) e.criticidad = criticidad(e.probabilidad, e.severidad);
  else e.probabilidad = e.severidad = e.criticidad = null;
}
function respondido(e) {
  if (e.q1 == null || e.q3 == null || e.q5 == null) return false;
  if (e.q1 === true && e.q2 == null) return false;
  if (e.q3 === true && e.q4 == null) return false;
  if (e.q5 === true && e.q6 == null) return false;
  if (sinProteccion(e) && (!e.probabilidad || !e.severidad)) return false;
  return true;
}
const parcial = (e) => !respondido(e) && PREGUNTAS.some((q) => e[q.k] != null);
function rutaPorEstado(ev) {
  switch (ev.estado) {
    case 'fase_a': return `#/eval/${ev.id}/matriz`;
    case 'fase_b': return `#/eval/${ev.id}/fase-b`;
    case 'completada': return `#/eval/${ev.id}/resultados`;
    default: return `#/eval/${ev.id}/documento`;
  }
}

/* =========================================================
   Toasts · indicador de guardado · loading · tooltips
   ========================================================= */

function toast(msg, tipo = 'info', { key, ms } = {}) {
  const cont = $('#toasts');
  if (key) $$(`.toast[data-key="${key}"]`, cont).forEach((t) => t.remove());
  const t = document.createElement('div');
  t.className = `toast ${tipo}`;
  if (key) t.dataset.key = key;
  const ic = tipo === 'ok' ? 'checkCircle' : tipo === 'err' ? 'alert' : 'info';
  t.innerHTML = `${icon(ic)}<div class="msg">${esc(msg)}</div><button class="icon-btn" style="width:22px;height:22px" aria-label="Cerrar">${icon('x')}</button>`;
  const quitar = () => { t.classList.add('out'); setTimeout(() => t.remove(), 250); };
  t.querySelector('button').onclick = quitar;
  cont.appendChild(t);
  while (cont.children.length > 4) cont.firstChild.remove();
  setTimeout(quitar, ms ?? (tipo === 'err' ? 5000 : 3000));
}

let saveIndTimer;
function saveInd(estado) {
  const el = $('#save-ind');
  clearTimeout(saveIndTimer);
  const map = { saving: ['Guardando…', ''], ok: ['Guardado ✓', 'ok'], err: ['Error al guardar', 'err'], editing: ['Editando…', ''] };
  const [txt, cls] = map[estado] || ['', ''];
  el.textContent = txt;
  el.className = `save-ind show ${cls}`;
  if (estado === 'ok') saveIndTimer = setTimeout(() => el.classList.remove('show'), 2200);
}

let loadingTimer;
function loading(on, texto = 'Procesando…', sub = '') {
  $('#loading').classList.toggle('hidden', !on);
  $('#loading-text').textContent = texto;
  $('#loading-sub').textContent = sub;
  clearInterval(loadingTimer);
  $('#loading-timer').textContent = '';
  if (on) {
    const t0 = Date.now();
    loadingTimer = setInterval(() => {
      const s = Math.floor((Date.now() - t0) / 1000);
      $('#loading-timer').textContent = `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
    }, 1000);
  }
}

(function tooltips() {
  const tip = $('#tooltip');
  let actual = null;
  const ocultar = () => { tip.classList.remove('show'); actual = null; };
  const mostrar = (el) => {
    actual = el;
    tip.textContent = el.dataset.tip;
    tip.classList.add('show');
    const r = el.getBoundingClientRect();
    const tw = tip.offsetWidth, th = tip.offsetHeight;
    const x = Math.max(8, Math.min(r.left + r.width / 2 - tw / 2, innerWidth - tw - 8));
    let y = r.top - th - 8;
    if (y < 8) y = r.bottom + 8;
    tip.style.left = `${x}px`;
    tip.style.top = `${y}px`;
  };
  document.addEventListener('mouseover', (e) => {
    const el = e.target.closest('[data-tip]');
    if (el === actual) return;
    if (el && el.dataset.tip) mostrar(el); else ocultar();
  });
  document.addEventListener('focusin', (e) => { const el = e.target.closest('[data-tip]'); if (el) mostrar(el); });
  document.addEventListener('focusout', ocultar);
  document.addEventListener('scroll', ocultar, true);
  document.addEventListener('click', ocultar);
})();

/* =========================================================
   Modales
   ========================================================= */

/**
 * Abre un modal. actions: [{ label, cls, value, primary, onClick(wrap) }]
 * onClick puede devolver false para mantener el modal abierto.
 */
function modal({ title, subtitle = '', body = '', actions = [], size = '', iconHtml = '', onMount }) {
  return new Promise((resolve) => {
    const wrap = document.createElement('div');
    wrap.className = 'modal-backdrop';
    wrap.innerHTML = `
      <form class="modal ${size}" role="dialog" aria-modal="true" novalidate>
        ${iconHtml}
        <div class="modal-head">
          <div><h2>${title}</h2>${subtitle ? `<p>${subtitle}</p>` : ''}</div>
          <button type="button" class="icon-btn" data-close aria-label="Cerrar">${icon('x')}</button>
        </div>
        <div class="modal-body">${body}</div>
        ${actions.length ? `<div class="modal-actions">${actions.map((a, i) => `
          <button type="${a.primary ? 'submit' : 'button'}" class="btn ${a.cls ?? (a.primary ? '' : 'btn-secondary')}" data-act="${i}">${a.label}</button>`).join('')}</div>` : ''}
      </form>`;
    $('#modal-root').appendChild(wrap);
    requestAnimationFrame(() => wrap.classList.add('show'));

    let cerrado = false;
    const close = (v) => {
      if (cerrado) return;
      cerrado = true;
      wrap.classList.remove('show');
      document.removeEventListener('keydown', onKey);
      setTimeout(() => wrap.remove(), 200);
      resolve(v);
    };
    const onKey = (e) => { if (e.key === 'Escape') close(null); };
    document.addEventListener('keydown', onKey);
    wrap.addEventListener('mousedown', (e) => { if (e.target === wrap) close(null); });
    $('[data-close]', wrap).onclick = () => close(null);

    const ejecutar = async (i, btn) => {
      const a = actions[i];
      if (!a.onClick) return close(a.value ?? null);
      btn.disabled = true;
      try {
        const r = await a.onClick(wrap);
        if (r === false) return;
        close(r ?? a.value ?? true);
      } finally { btn.disabled = false; }
    };
    $$('[data-act]', wrap).forEach((b) => {
      if (b.type !== 'submit') b.onclick = () => ejecutar(Number(b.dataset.act), b);
    });
    $('form', wrap).addEventListener('submit', (e) => {
      e.preventDefault();
      const i = actions.findIndex((a) => a.primary);
      if (i >= 0) ejecutar(i, $(`[data-act="${i}"]`, wrap));
    });
    onMount?.(wrap);
  });
}

function confirmar(titulo, mensaje, etiqueta = 'Eliminar') {
  return modal({
    title: titulo,
    iconHtml: `<div class="modal-icon danger">${icon('trash', 'ic-lg')}</div>`,
    body: `<p class="muted" style="margin:0">${mensaje}</p>`,
    actions: [{ label: 'Cancelar', value: false }, { label: etiqueta, cls: 'btn-danger', primary: true, value: true }],
  }).then((v) => v === true);
}

/** Marca en rojo los campos [data-required] vacíos. Devuelve true si todo es válido. */
function validar(cont) {
  let ok = true;
  $$('[data-required]', cont).forEach((el) => {
    const vacio = !el.value.trim();
    el.classList.toggle('invalid', vacio);
    const field = el.closest('.field');
    field?.querySelector('.field-error')?.remove();
    if (vacio) {
      if (ok) el.focus();
      ok = false;
      field?.insertAdjacentHTML('beforeend', '<div class="field-error">Este campo es obligatorio.</div>');
      el.addEventListener('input', () => { el.classList.remove('invalid'); field?.querySelector('.field-error')?.remove(); }, { once: true });
    }
  });
  return ok;
}

/* =========================================================
   Shell: sidebar, tema, breadcrumbs, router
   ========================================================= */

const tema = () => document.documentElement.dataset.theme || 'dark';
function setTema(t) {
  document.documentElement.dataset.theme = t;
  store.set('tema', t);
  renderSidebar();
}

let navActivo = 'evaluaciones';
function renderSidebar() {
  const dark = tema() === 'dark';
  $('#sidebar').innerHTML = `
    <a href="#/" class="brand">
      <span class="brand-logo">${icon('shield', 'ic-lg')}</span>
      <span><span class="brand-name">ErrorProtect</span><span class="brand-sub">Protección contra errores</span></span>
    </a>
    <nav class="nav">
      <a class="nav-item ${navActivo === 'evaluaciones' ? 'active' : ''}" href="#/">${icon('clipboard')} Evaluaciones</a>
      <a class="nav-item ${navActivo === 'metricas' ? 'active' : ''}" href="#/metricas">${icon('chart')} Métricas</a>
      <button type="button" class="nav-item" id="nav-config">${icon('gear')} Configuración</button>
    </nav>
    <div class="nav-bottom">
      <div class="nav-sep"></div>
      <button type="button" class="nav-item" id="nav-tema">${icon(dark ? 'sun' : 'moon')} ${dark ? 'Modo claro' : 'Modo oscuro'}</button>
      <div class="version">${icon('info')} v1.0 — ISO 25023</div>
    </div>`;
  $('#nav-config').onclick = () => { document.body.classList.remove('nav-open'); abrirConfiguracion(); };
  $('#nav-tema').onclick = () => setTema(dark ? 'light' : 'dark');
}

function setCrumbs(items) {
  $('#crumbs').innerHTML = items.map((it, i) => {
    const last = i === items.length - 1;
    const sep = i ? '<span class="sep">›</span>' : '';
    return last || !it.href ? `${sep}<span class="${last ? 'current' : ''}">${esc(it.label)}</span>` : `${sep}<a href="${it.href}">${esc(it.label)}</a>`;
  }).join('');
}

let keyHandler = null;
document.addEventListener('keydown', (e) => {
  if (!keyHandler || $('.modal-backdrop')) return;
  if (['TEXTAREA', 'INPUT', 'SELECT'].includes(document.activeElement?.tagName)) return;
  keyHandler(e);
});

$('#btn-menu').innerHTML = icon('menu', 'ic-lg');
$('#btn-menu').onclick = () => document.body.classList.toggle('nav-open');
$('#sidebar-backdrop').onclick = () => document.body.classList.remove('nav-open', 'drawer-open');

let rutaSeq = 0;
window.addEventListener('hashchange', route);
window.addEventListener('DOMContentLoaded', () => { renderSidebar(); route(); });

async function route() {
  const token = ++rutaSeq;
  const vigente = () => token === rutaSeq;
  document.body.classList.remove('nav-open', 'drawer-open');
  keyHandler = null;
  view.onclick = null;
  const partes = location.hash.replace(/^#\/?/, '').split('/').filter(Boolean);

  navActivo = partes[0] === 'metricas' ? 'metricas' : 'evaluaciones';
  renderSidebar();
  window.scrollTo(0, 0);
  view.classList.remove('enter');
  void view.offsetWidth; // reinicia la animación de entrada
  view.classList.add('enter');

  try {
    if (partes.length === 0) return await vistaLista(vigente);
    if (partes[0] === 'nueva') return await vistaLista(vigente, true);
    if (partes[0] === 'metricas') return await vistaMetricas(vigente);
    if (partes[0] === 'eval' && partes[1]) {
      const id = Number(partes[1]);
      const sub = partes[2] || 'documento';
      view.innerHTML = skeletonPanel();
      if (sub === 'resultados') return await vistaResultados(id, vigente);
      const ev = await API.obtener(id);
      if (!vigente()) return;
      if (sub === 'documento') return await vistaDocumento(ev, vigente);
      if (sub === 'matriz') return vistaMatriz(ev);
      if (sub === 'fase-b') return vistaFaseB(ev);
    }
    setCrumbs([{ label: 'Evaluaciones', href: '#/' }, { label: 'No encontrado' }]);
    view.innerHTML = estadoVacio('alert', 'Página no encontrada', 'La dirección no corresponde a ninguna sección.', '<a class="btn" href="#/">Volver a evaluaciones</a>');
  } catch (err) {
    if (!vigente()) return;
    view.innerHTML = estadoVacio('alert', 'No se pudo cargar', esc(err.message), '<a class="btn btn-secondary" href="#/">Volver a evaluaciones</a>');
    toast(err.message, 'err');
  }
}

const estadoVacio = (ic, titulo, texto, acciones = '') => `
  <div class="empty-state">
    <div class="empty-illu">${icon(ic, 'ic-xl')}</div>
    <h2>${titulo}</h2><p>${texto}</p>${acciones}
  </div>`;

const skeletonPanel = () => `
  <div class="skeleton" style="height:28px;width:280px;margin-bottom:12px"></div>
  <div class="skeleton" style="height:14px;width:200px;margin-bottom:28px"></div>
  <div class="panel"><div class="skeleton" style="height:18px;width:40%;margin-bottom:16px"></div>
  <div class="skeleton" style="height:120px"></div></div>`;

const skeletonCards = (n) => Array.from({ length: n }, () => `
  <div class="ecard sk-card">
    <div class="ecard-badges"><div class="skeleton" style="height:20px;width:90px;border-radius:999px"></div><div class="skeleton" style="height:20px;width:130px;border-radius:999px"></div></div>
    <div class="skeleton" style="height:20px;width:60%;margin-top:6px"></div>
    <div class="skeleton" style="height:13px;width:90%"></div>
    <div class="skeleton" style="height:13px;width:70%"></div>
    <div class="ecard-foot"><div class="skeleton" style="height:12px;width:110px"></div><div class="skeleton" style="height:32px;width:80px;border-radius:8px"></div></div>
  </div>`).join('');

/* =========================================================
   Pantalla 1: Lista de evaluaciones
   ========================================================= */

async function vistaLista(vigente, abrirCrear = false) {
  setCrumbs([{ label: 'Evaluaciones' }]);
  view.innerHTML = `
    <div class="page-head">
      <div><h1>Mis evaluaciones</h1><p class="muted">Protección contra errores de usuario · UEp-1-G, UEp-2-S, UEp-3-S</p></div>
      <div class="toolbar">
        <div class="search">${icon('search')}<input type="search" id="buscar" placeholder="Buscar sistema…" aria-label="Buscar"></div>
        <button class="btn btn-outline" id="btn-crear">${icon('plus')} Crear evaluación</button>
      </div>
    </div>
    <div id="lista"><div class="cards">${skeletonCards(6)}</div></div>`;
  $('#btn-crear').onclick = () => abrirCrearModal();
  if (abrirCrear) abrirCrearModal(true);

  const evs = await API.listar();
  if (!vigente()) return;

  const pintar = (filtro = '') => {
    const f = filtro.trim().toLowerCase();
    const items = f ? evs.filter((e) => [e.nombre, e.evaluador, e.version, e.documentoFuente].some((x) => (x || '').toLowerCase().includes(f))) : evs;
    if (evs.length === 0) {
      $('#lista').innerHTML = estadoVacio('clipboard', 'No tienes evaluaciones aún',
        'Crea tu primera evaluación: sube la documentación del sistema, genera la matriz SHERPA con IA y responde Q1–Q6.',
        `<button class="btn" id="btn-crear-vacio">${icon('plus')} Crear mi primera evaluación</button>`);
      $('#btn-crear-vacio').onclick = () => abrirCrearModal();
      return;
    }
    if (items.length === 0) {
      $('#lista').innerHTML = `<div class="empty-inline">Ninguna evaluación coincide con “${esc(filtro)}”.</div>`;
      return;
    }
    $('#lista').innerHTML = `<div class="cards">${items.map(tarjetaEvaluacion).join('')}</div>`;
  };
  pintar();
  $('#buscar').addEventListener('input', (e) => pintar(e.target.value));

  $('#lista').addEventListener('click', async (e) => {
    const card = e.target.closest('.ecard[data-id]');
    if (!card) return;
    const ev = evs.find((x) => x.id === Number(card.dataset.id));
    if (e.target.closest('[data-del]')) {
      e.stopPropagation();
      const ok = await confirmar('¿Eliminar evaluación?', `Se eliminará <strong>${esc(ev.nombre)}</strong> con su matriz, respuestas y resultados. Esta acción no se puede deshacer.`);
      if (!ok) return;
      try {
        await API.eliminar(ev.id);
        evs.splice(evs.indexOf(ev), 1);
        pintar($('#buscar').value);
        toast('Evaluación eliminada', 'ok');
      } catch (err) { toast(err.message, 'err'); }
      return;
    }
    go(rutaPorEstado(ev));
  });
  $('#lista').addEventListener('keydown', (e) => {
    const card = e.target.closest('.ecard[data-id]');
    if (card && e.key === 'Enter' && e.target === card) card.click();
  });
}

function tarjetaEvaluacion(e) {
  const desc = [e.version && `Versión ${e.version}`, e.evaluador && `Evaluador: ${e.evaluador}`, e.documentoFuente && `📄 ${e.documentoFuente}`]
    .filter(Boolean).map(esc).join(' · ') || 'Evaluación de protección contra errores de usuario según ISO/IEC 25023.';
  return `
    <article class="ecard" data-id="${e.id}" tabindex="0">
      <div class="ecard-badges">${estadoBadge(e.estado)}<span class="badge badge-outline">Protección de errores</span></div>
      <h3>${esc(e.nombre)}</h3>
      <div class="ecard-desc">${desc}</div>
      <div class="ecard-meta">
        ${e.totalErrores ? `<span class="badge b-grey">${e.totalErrores} errores</span>` : ''}
        ${e.nivelProteccion ? `${nivelBadge(e.nivelProteccion)}<span class="badge b-grey">Promedio ${fmtNum(e.promedioGeneral)}</span>` : ''}
      </div>
      <div class="ecard-foot">
        <small>Creada: ${fmtFecha(e.fechaCreacion)}</small>
        <div class="actions">
          <button type="button" class="icon-btn danger" data-del data-tip="Eliminar evaluación" aria-label="Eliminar">${icon('trash')}</button>
          <button type="button" class="btn btn-sm">Evaluar</button>
        </div>
      </div>
    </article>`;
}

function abrirCrearModal(desdeRuta = false) {
  modal({
    title: 'Nueva evaluación',
    subtitle: 'Datos del sistema de software a evaluar.',
    body: `
      <div class="field"><label for="m-nombre">Nombre del sistema <span class="req">*</span></label>
        <input type="text" id="m-nombre" data-required maxlength="200" placeholder="p. ej. SIGES"></div>
      <div class="field-row">
        <div class="field"><label for="m-version">Versión</label><input type="text" id="m-version" maxlength="50" placeholder="p. ej. 1.0.3"></div>
        <div class="field"><label for="m-evaluador">Evaluador</label><input type="text" id="m-evaluador" maxlength="120" placeholder="Nombre del evaluador" value="${esc(store.get('evaluador') || '')}"></div>
      </div>`,
    actions: [
      { label: 'Cancelar', value: null },
      {
        label: `${icon('plus')} Crear evaluación`, primary: true,
        onClick: async (w) => {
          if (!validar(w)) return false;
          const dto = { nombre: $('#m-nombre', w).value.trim(), version: $('#m-version', w).value.trim(), evaluador: $('#m-evaluador', w).value.trim() };
          try {
            const ev = await API.crear(dto);
            if (dto.evaluador) store.set('evaluador', dto.evaluador);
            toast(`Evaluación “${dto.nombre}” creada`, 'ok');
            return ev;
          } catch (err) { toast(err.message, 'err'); return false; }
        },
      },
    ],
    onMount: (w) => $('#m-nombre', w).focus(),
  }).then((ev) => {
    if (ev && ev.id) go(`#/eval/${ev.id}/documento`);
    else if (desdeRuta) history.replaceState(null, '', '#/');
  });
}

/* =========================================================
   Métricas (resumen global)
   ========================================================= */

async function vistaMetricas(vigente) {
  setCrumbs([{ label: 'Métricas' }]);
  view.innerHTML = `<div class="page-head"><div><h1>Métricas</h1><p class="muted">Resumen global de todas las evaluaciones.</p></div></div>${skeletonPanel()}`;
  const evs = await API.listar();
  if (!vigente()) return;

  if (!evs.length) {
    view.innerHTML = `<div class="page-head"><div><h1>Métricas</h1></div></div>` +
      estadoVacio('chart', 'Sin datos todavía', 'Las métricas aparecerán cuando completes tu primera evaluación.', '<a class="btn" href="#/nueva">Crear evaluación</a>');
    return;
  }
  const comp = evs.filter((e) => e.estado === 'completada');
  const proms = comp.map((e) => e.promedioGeneral).filter((v) => v != null);
  const promGlobal = proms.length ? proms.reduce((a, b) => a + b, 0) / proms.length : null;
  const totalErr = evs.reduce((a, e) => a + (e.totalErrores || 0), 0);
  const niveles = ['Muy alto', 'Alto', 'Medio', 'Bajo'];
  const colorNivel = { 'Muy alto': 'var(--green)', Alto: 'var(--cyan)', Medio: 'var(--orange)', Bajo: 'var(--red)' };
  const maxN = Math.max(1, ...niveles.map((n) => comp.filter((e) => e.nivelProteccion === n).length));
  const maxE = Math.max(1, ...Object.keys(ESTADOS).map((k) => evs.filter((e) => e.estado === k).length));
  const colorEstado = { en_progreso: 'var(--orange)', fase_a: 'var(--primary)', fase_b: 'var(--cyan)', completada: 'var(--green)' };

  view.innerHTML = `
    <div class="page-head"><div><h1>Métricas</h1><p class="muted">Resumen global de todas las evaluaciones.</p></div></div>
    <div class="kpis">
      <div class="kpi"><div class="label">Evaluaciones</div><b>${evs.length}</b></div>
      <div class="kpi"><div class="label">Completadas</div><b>${comp.length}</b></div>
      <div class="kpi"><div class="label">Errores analizados</div><b>${totalErr}</b></div>
      <div class="kpi"><div class="label">Promedio global</div><b>${fmtNum(promGlobal)}</b></div>
    </div>
    <div class="summary-row">
      <div class="panel" style="margin:0">
        <div class="panel-head"><h2>Nivel de protección</h2><span class="count">${comp.length} completadas</span></div>
        <div class="hbars">${niveles.map((n) => {
          const c = comp.filter((e) => e.nivelProteccion === n).length;
          return `<div class="hbar-row"><span>${n}</span><div class="hbar"><div style="width:${(c / maxN) * 100}%;background:${colorNivel[n]}"></div></div><b class="num">${c}</b></div>`;
        }).join('')}</div>
      </div>
      <div class="panel" style="margin:0">
        <div class="panel-head"><h2>Estado de las evaluaciones</h2></div>
        <div class="hbars">${Object.entries(ESTADOS).map(([k, s]) => {
          const c = evs.filter((e) => e.estado === k).length;
          return `<div class="hbar-row"><span>${s.label}</span><div class="hbar"><div style="width:${(c / maxE) * 100}%;background:${colorEstado[k]}"></div></div><b class="num">${c}</b></div>`;
        }).join('')}</div>
      </div>
    </div>
    <div class="panel">
      <div class="panel-head"><h2>Ranking de evaluaciones completadas</h2></div>
      ${comp.length ? `<div class="table-wrap"><table>
        <thead><tr><th>#</th><th>Sistema</th><th>Versión</th><th>Errores</th><th class="num">Promedio</th><th>Nivel</th><th></th></tr></thead>
        <tbody>${[...comp].sort((a, b) => (b.promedioGeneral ?? -1) - (a.promedioGeneral ?? -1)).map((e, i) => `
          <tr><td class="muted">${i + 1}</td><td><strong>${esc(e.nombre)}</strong></td><td>${esc(e.version || '—')}</td><td>${e.totalErrores}</td>
          <td class="num"><strong>${fmtNum(e.promedioGeneral)}</strong></td><td>${nivelBadge(e.nivelProteccion)}</td>
          <td class="actions-cell"><a class="btn btn-sm btn-secondary" href="#/eval/${e.id}/resultados">Ver reporte</a></td></tr>`).join('')}
        </tbody></table></div>` : '<div class="empty-inline">Aún no hay evaluaciones completadas.</div>'}
    </div>`;
}

/* =========================================================
   Configuración (modal)
   ========================================================= */

let promptDefaultCache = null;
async function obtenerPromptDefault() {
  if (promptDefaultCache === null) {
    try { promptDefaultCache = (await API.promptDefault()).prompt; } catch { promptDefaultCache = ''; }
  }
  return promptDefaultCache;
}

function abrirConfiguracion() {
  const personalizado = !!store.get('prompt-personalizado');
  modal({
    title: 'Configuración',
    subtitle: 'Motor de IA y preferencias de este navegador.',
    size: 'lg',
    body: `
      <div class="cfg-section">
        <h3>${icon('server')} Motor de IA (Groq) — servidor</h3>
        <p>Por seguridad, la API key y el modelo se configuran <strong>solo en el servidor</strong> y nunca se envían al navegador. Edita la sección <span class="mono">Groq</span> de <span class="mono">appsettings.json</span> o usa <em>user-secrets</em> y reinicia la aplicación:</p>
        <pre class="snippet">dotnet user-secrets set "Groq:ApiKey" "gsk_…"
dotnet user-secrets set "Groq:Model" "openai/gpt-oss-120b"</pre>
        <p style="margin:10px 0 0">Otras claves: <span class="mono">Temperature</span>, <span class="mono">MaxTokens</span>, <span class="mono">MaxInputChars</span>, <span class="mono">ReasoningEffort</span>.</p>
      </div>
      <div class="cfg-section">
        <h3>${icon('sliders')} Preferencias</h3>
        <div class="field-row" style="margin-top:12px">
          <div class="field" style="margin:0"><label for="cfg-evaluador">Evaluador por defecto</label>
            <input type="text" id="cfg-evaluador" value="${esc(store.get('evaluador') || '')}" placeholder="Se precarga al crear evaluaciones"></div>
          <div class="field" style="margin:0"><label for="cfg-tema">Tema</label>
            <select id="cfg-tema"><option value="dark" ${tema() === 'dark' ? 'selected' : ''}>Oscuro (predeterminado)</option><option value="light" ${tema() === 'light' ? 'selected' : ''}>Claro</option></select></div>
        </div>
      </div>
      <div class="cfg-section" style="margin:0">
        <h3>${icon('sparkle')} Prompt de generación</h3>
        <p style="margin-bottom:12px">Estado: ${personalizado ? '<span class="badge b-orange">Personalizado</span>' : '<span class="badge b-green">Predeterminado</span>'}. El prompt se edita en la Fase A de cada evaluación.</p>
        <button type="button" class="btn btn-secondary btn-sm" id="cfg-reset" ${personalizado ? '' : 'disabled'}>${icon('refresh')} Restablecer al predeterminado</button>
      </div>`,
    actions: [
      { label: 'Cancelar' },
      {
        label: 'Guardar', primary: true,
        onClick: (w) => {
          const ev = $('#cfg-evaluador', w).value.trim();
          if (ev) store.set('evaluador', ev); else store.del('evaluador');
          const t = $('#cfg-tema', w).value;
          if (t !== tema()) setTema(t);
          toast('Preferencias guardadas', 'ok');
          return true;
        },
      },
    ],
    onMount: (w) => {
      $('#cfg-reset', w).onclick = (e) => {
        store.del('prompt-personalizado');
        e.currentTarget.disabled = true;
        e.currentTarget.previousElementSibling.innerHTML = 'Estado: <span class="badge b-green">Predeterminado</span>. El prompt se edita en la Fase A de cada evaluación.';
        toast('Prompt restablecido', 'ok');
      };
    },
  });
}

/* =========================================================
   Encabezado de evaluación + stepper
   ========================================================= */

function crumbsEval(ev, fase, extra) {
  const items = [{ label: 'Evaluaciones', href: '#/' }, { label: ev.nombre, href: rutaPorEstado(ev) }, { label: FASES[fase] }];
  if (extra) { items[2].href = `#/eval/${ev.id}/${fase}`; items.push({ label: extra }); }
  setCrumbs(items);
}

function encabezado(ev, activo) {
  const tieneMatriz = (ev.errores?.length || 0) > 0;
  const pasos = [
    ['documento', 'Fase A · Documento', true],
    ['matriz', 'Revisar matriz', tieneMatriz || (ev.pasos?.length || 0) > 0],
    ['fase-b', 'Fase B · Q1–Q6', tieneMatriz],
    ['resultados', 'Resultados', ev.estado === 'completada'],
  ];
  const idx = pasos.findIndex((p) => p[0] === activo);
  return `
    <div class="eval-head">
      <div class="page-head" style="margin-bottom:0">
        <div>
          <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">
            <h1>${esc(ev.nombre)}</h1>${estadoBadge(ev.estado)}${ev.nivelProteccion ? nivelBadge(ev.nivelProteccion) : ''}
          </div>
          <div class="meta">
            ${ev.version ? `<span>${icon('tag')} v${esc(ev.version)}</span>` : ''}
            ${ev.evaluador ? `<span>${icon('user')} ${esc(ev.evaluador)}</span>` : ''}
            <span>${icon('calendar')} ${fmtFecha(ev.fechaCreacion)}</span>
            ${ev.documentoFuente ? `<span>${icon('file')} ${esc(ev.documentoFuente)}</span>` : ''}
          </div>
        </div>
      </div>
    </div>
    <nav class="stepper no-print">
      ${pasos.map(([k, label, ok], i) => `
        <a class="step ${i === idx ? 'active' : i < idx ? 'done' : ''} ${ok ? '' : 'disabled'}" href="#/eval/${ev.id}/${k}">
          <span class="n">${i < idx ? icon('check', '') : i + 1}</span>${label}
        </a>`).join('')}
    </nav>`;
}

/* =========================================================
   Pantalla 3: Fase A — Documento
   ========================================================= */

/** Resumen y advertencias de la última generación de cada evaluación (se muestran en la matriz). */
const ultimaGeneracion = new Map();

/** Traduce el fallo del endpoint /generar a un mensaje accionable para el evaluador. */
function mensajeErrorGeneracion(err) {
  switch (err.tipo) {
    case 'ApiKey': return 'API key de Groq inválida — revisa Groq:ApiKey (ve a Configuración para ver cómo cambiarla).';
    case 'RateLimit': return `Límite de Groq alcanzado — espera unos segundos e inténtalo de nuevo. ${err.message}`;
    case 'Timeout': return 'La generación tardó demasiado — intenta con un documento más corto.';
    case 'Modelo': return `${err.message} (ve a Configuración para ver cómo cambiar el modelo).`;
    case 'Conexion': return 'No se pudo conectar con Groq — verifica tu conexión a internet.';
    default: break;
  }
  if (err.status === 429) return 'Límite alcanzado — espera unos segundos e inténtalo de nuevo.';
  if (err.status === 504) return 'La generación tardó demasiado — intenta con un documento más corto.';
  return err.message;
}

async function vistaDocumento(ev, vigente) {
  crumbsEval(ev, 'documento');
  const def = await obtenerPromptDefault();
  if (!vigente()) return;
  const promptGuardado = store.get('prompt-personalizado');
  let archivo = null;

  view.innerHTML = `
    ${encabezado(ev, 'documento')}
    ${ev.errores.length ? `<div class="notice notice-warn">${icon('alert')}<div>Esta evaluación ya tiene una matriz (${ev.pasos.length} pasos, ${ev.errores.length} errores). Generar de nuevo <strong>reemplazará</strong> la matriz y las respuestas Q1–Q6. <a href="#/eval/${ev.id}/matriz">Ir a la matriz →</a></div></div>` : ''}
    <div class="panel">
      <div class="panel-head"><div><h2>1. Documento del sistema</h2><p class="muted" style="margin:4px 0 0">Manual de usuario, casos de uso o documentación funcional.</p></div></div>
      <div class="dropzone" id="dz" tabindex="0" role="button" aria-label="Seleccionar archivo">
        ${icon('upload', 'ic-xl')}
        <strong>Arrastra tu archivo aquí o haz clic para seleccionar</strong>
        <div class="sub">PDF, DOCX o TXT — máx. 10 MB</div>
        <div id="file-info"></div>
      </div>
      <input type="file" id="file" accept=".pdf,.docx,.txt" hidden>
    </div>
    <div class="panel">
      <div class="panel-head">
        <div><h2>2. Prompt de generación</h2><p class="muted" style="margin:4px 0 0">HTA + HEA (SHERPA) + cadenas. Se envía al modelo como instrucción del sistema.</p></div>
        <div style="display:flex;gap:8px;align-items:center">
          <span id="prompt-estado"></span>
          <button class="btn btn-secondary btn-sm" id="btn-reset-prompt" type="button">${icon('refresh')} Restaurar</button>
        </div>
      </div>
      <textarea id="prompt" rows="18" class="code" spellcheck="false">${esc(promptGuardado || def)}</textarea>
    </div>
    <div class="gen-actions">
      ${ev.errores.length ? `<a class="btn btn-secondary" href="#/eval/${ev.id}/matriz">Ver matriz actual</a>` : ''}
      <button class="btn" id="btn-generar" disabled>${icon('sparkle')} Generar matriz con IA</button>
    </div>`;

  const dz = $('#dz'), input = $('#file'), btn = $('#btn-generar');
  const marcarPrompt = () => {
    const custom = $('#prompt').value.trim() !== def.trim();
    $('#prompt-estado').innerHTML = custom ? '<span class="badge b-orange">Personalizado</span>' : '<span class="badge b-green">Predeterminado</span>';
  };
  marcarPrompt();

  const elegir = (f) => {
    if (!f) return;
    const ext = f.name.split('.').pop().toLowerCase();
    if (!['pdf', 'docx', 'txt'].includes(ext)) return toast('Formato no soportado. Usa PDF, DOCX o TXT.', 'err');
    if (f.size > 10 * 1024 * 1024) return toast('El archivo supera 10 MB.', 'err');
    archivo = f;
    const kb = f.size / 1024;
    $('#file-info').innerHTML = `<span class="file-chip">${icon('file')} ${esc(f.name)} <span class="badge b-purple">${ext.toUpperCase()}</span> <small>${kb >= 1024 ? (kb / 1024).toFixed(1) + ' MB' : Math.max(1, Math.round(kb)) + ' KB'}</small>
      <button type="button" class="icon-btn danger" id="quitar-archivo" style="width:26px;height:26px" data-tip="Quitar archivo">${icon('x')}</button></span>`;
    btn.disabled = false;
  };
  dz.addEventListener('click', (e) => {
    if (e.target.closest('#quitar-archivo')) {
      archivo = null; input.value = ''; $('#file-info').innerHTML = ''; btn.disabled = true;
      return;
    }
    if (!e.target.closest('.file-chip')) input.click();
  });
  dz.addEventListener('keydown', (e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); input.click(); } });
  input.addEventListener('change', () => elegir(input.files[0]));
  ['dragenter', 'dragover'].forEach((t) => dz.addEventListener(t, (e) => { e.preventDefault(); dz.classList.add('over'); }));
  ['dragleave', 'drop'].forEach((t) => dz.addEventListener(t, (e) => { e.preventDefault(); dz.classList.remove('over'); }));
  dz.addEventListener('drop', (e) => elegir(e.dataTransfer.files[0]));

  $('#prompt').addEventListener('input', (e) => {
    const v = e.target.value;
    if (v.trim() === def.trim()) store.del('prompt-personalizado'); else store.set('prompt-personalizado', v);
    marcarPrompt();
  });
  $('#btn-reset-prompt').addEventListener('click', () => {
    $('#prompt').value = def;
    store.del('prompt-personalizado');
    marcarPrompt();
    toast('Prompt restaurado', 'ok');
  });

  btn.addEventListener('click', async () => {
    if (!archivo) return;
    if (!$('#prompt').value.trim()) {
      $('#prompt').classList.add('invalid');
      $('#prompt').addEventListener('input', () => $('#prompt').classList.remove('invalid'), { once: true });
      return toast('El prompt no puede estar vacío.', 'err');
    }
    if (ev.errores.length && !(await confirmar('¿Reemplazar la matriz actual?', 'Se eliminarán los pasos, errores y respuestas Q1–Q6 existentes de esta evaluación.', 'Reemplazar'))) return;
    const fd = new FormData();
    fd.append('file', archivo);
    fd.append('prompt', $('#prompt').value);
    btn.disabled = true;
    loading(true, 'Generando matriz con IA…', 'Esto puede tardar hasta 2 minutos. Extrayendo texto y aplicando HTA + HEA (SHERPA).');
    try {
      const r = await API.generar(ev.id, fd);
      ultimaGeneracion.set(ev.id, { resumen: r.resumen, advertencias: r.advertencias || [], truncado: r.truncado, caracteresDocumento: r.caracteresDocumento, caracteresEnviados: r.caracteresEnviados });
      toast(`Matriz generada: ${r.resumen.tareas} tareas, ${r.resumen.pasos} pasos, ${r.resumen.errores} errores.`, 'ok', { ms: 4000 });
      go(`#/eval/${ev.id}/matriz`);
    } catch (err) {
      toast(mensajeErrorGeneracion(err), 'err', { ms: 8000 });
    } finally {
      loading(false);
      btn.disabled = !archivo;
    }
  });
}

/* =========================================================
   Pantalla 4: Revisar matriz (HTA + HEA + cadenas)
   ========================================================= */

function vistaMatriz(ev) {
  const id = ev.id;
  crumbsEval(ev, 'matriz');
  const acciones = Object.fromEntries(ev.pasos.map((p) => [p.pasoId, p]));
  const conCadena = ev.errores.filter((e) => e.origenId || e.derivadoIds || e.puntoRecuperacion);
  const mostrarTodas = store.get(`cad-todas-${id}`) === '1' || conCadena.length === 0;
  const btnAcc = (tipo, rid) => `
    <button type="button" class="icon-btn" data-edit-${tipo}="${rid}" data-tip="Editar" aria-label="Editar">${icon('edit')}</button>
    <button type="button" class="icon-btn danger" data-del-${tipo}="${rid}" data-tip="Eliminar" aria-label="Eliminar">${icon('trash')}</button>`;

  view.innerHTML = `
    ${encabezado(ev, 'matriz')}
    ${resumenGeneracion(id)}
    <div class="notice notice-info">${icon('info')}<div>Revisa la matriz generada por la IA. Edita cualquier fila con ${icon('edit')}, elimínala con ${icon('trash')} o agrega filas nuevas. Pasa el cursor sobre los códigos SHERPA y los mecanismos para ver su significado.</div></div>

    <div class="panel">
      <div class="panel-head"><h2>HTA — Tareas y pasos del usuario <span class="count">${ev.pasos.length}</span></h2>
        <button type="button" class="btn btn-secondary btn-sm" data-add-paso>${icon('plus')} Agregar paso</button></div>
      ${ev.pasos.length ? `<div class="table-wrap"><table>
        <thead><tr><th>Tarea</th><th>Nombre de la tarea</th><th>Paso</th><th>Acción del usuario</th><th class="num">Errores</th><th></th></tr></thead>
        <tbody>${ev.pasos.map((p) => `
          <tr>
            <td class="mono">${esc(p.tareaId)}</td><td>${esc(p.tarea)}</td><td class="mono"><strong>${esc(p.pasoId)}</strong></td>
            <td class="wrap">${esc(p.accion)}</td>
            <td class="num">${ev.errores.filter((e) => e.pasoId === p.pasoId).length}</td>
            <td class="actions-cell">${btnAcc('paso', p.id)}</td>
          </tr>`).join('')}</tbody></table></div>` : '<div class="empty-inline">Sin pasos.</div>'}
    </div>

    <div class="panel">
      <div class="panel-head"><h2>HEA — Errores humanos (SHERPA) <span class="count">${ev.errores.length}</span></h2>
        <button type="button" class="btn btn-secondary btn-sm" data-add-error ${ev.pasos.length ? '' : 'disabled data-tip="Primero agrega un paso en la HTA"'}>${icon('plus')} Agregar error</button></div>
      ${ev.errores.length ? `<div class="table-wrap"><table>
        <thead><tr><th>ID</th><th>Paso</th><th>Código</th><th>Error</th><th>Consecuencia</th><th>Mecanismo</th><th></th></tr></thead>
        <tbody>${ev.errores.map((e) => `
          <tr>
            <td class="mono"><strong>${esc(e.errorId)}</strong></td>
            <td class="mono"><span ${acciones[e.pasoId] ? `data-tip="${esc(acciones[e.pasoId].accion)}"` : ''}>${esc(e.pasoId)}</span></td>
            <td>${sherpaBadge(e.codigoSherpa)}</td>
            <td class="wrap">${esc(e.descripcion)}</td>
            <td class="wrap">${esc(e.consecuencia)}</td>
            <td>${mecBadge(e.mecanismo)}</td>
            <td class="actions-cell">${btnAcc('error', e.id)}</td>
          </tr>`).join('')}</tbody></table></div>` : '<div class="empty-inline">Sin errores.</div>'}
    </div>

    <div class="panel">
      <div class="panel-head">
        <h2>Cadenas de error <span class="count">${conCadena.length} con enlace</span></h2>
        <label class="table-filter"><input type="checkbox" id="chk-todas" ${mostrarTodas ? 'checked' : ''}> Mostrar todos los errores</label>
      </div>
      <p class="muted">Origen → error → derivados. El punto de recuperación es el paso donde el error puede detectarse.</p>
      <div class="table-wrap"><table>
        <thead><tr><th>Error</th><th>Descripción</th><th>Origen</th><th>Derivados</th><th>Punto de recuperación</th><th></th></tr></thead>
        <tbody id="t-cad">${ev.errores.map((e) => {
          const enlazado = e.origenId || e.derivadoIds || e.puntoRecuperacion;
          return `<tr class="${enlazado ? '' : 'suelto'} ${!enlazado && !mostrarTodas ? 'hidden' : ''}">
            <td class="mono"><strong>${esc(e.errorId)}</strong></td>
            <td class="wrap muted">${esc(e.descripcion)}</td>
            <td class="mono">${esc(e.origenId || '—')}</td>
            <td class="mono">${esc(e.derivadoIds || '—')}</td>
            <td class="mono">${e.puntoRecuperacion ? `<span ${acciones[e.puntoRecuperacion] ? `data-tip="${esc(acciones[e.puntoRecuperacion].accion)}"` : ''}>${esc(e.puntoRecuperacion)}</span>` : '—'}</td>
            <td class="actions-cell"><button type="button" class="icon-btn" data-edit-error="${e.id}" data-tip="Editar cadena" aria-label="Editar">${icon('edit')}</button></td>
          </tr>`;
        }).join('')}</tbody></table></div>
    </div>

    <div class="gen-actions">
      <a class="btn btn-secondary" href="#/eval/${id}/documento">${icon('refresh')} Volver a extraer</a>
      <button class="btn" id="btn-faseb" ${ev.errores.length ? '' : 'disabled'}>Continuar a Fase B ${icon('right')}</button>
    </div>`;

  $('#chk-todas').addEventListener('change', (e) => {
    store.set(`cad-todas-${id}`, e.target.checked ? '1' : '0');
    $$('#t-cad tr.suelto').forEach((tr) => tr.classList.toggle('hidden', !e.target.checked));
  });

  view.onclick = async (e) => {
    const b = e.target.closest('button');
    if (!b) return;
    if (b.dataset.editPaso) editarPaso(ev, ev.pasos.find((p) => p.id === Number(b.dataset.editPaso)));
    else if (b.dataset.editError) editarError(ev, ev.errores.find((x) => x.id === Number(b.dataset.editError)));
    else if (b.hasAttribute('data-cerrar-resumen')) { ultimaGeneracion.delete(id); b.closest('.notice').remove(); }
    else if (b.hasAttribute('data-add-paso')) editarPaso(ev, null);
    else if (b.hasAttribute('data-add-error')) editarError(ev, null);
    else if (b.dataset.delPaso) {
      const p = ev.pasos.find((x) => x.id === Number(b.dataset.delPaso));
      const n = ev.errores.filter((x) => x.pasoId === p.pasoId).length;
      if (!(await confirmar(`¿Eliminar el paso ${esc(p.pasoId)}?`, `“${esc(p.accion)}”${n ? `<br><br>También se eliminarán sus <strong>${n} error(es)</strong> asociados.` : ''}`))) return;
      try {
        await API.eliminarPaso(id, p.id, true);
        ev.pasos = ev.pasos.filter((x) => x.id !== p.id);
        ev.errores = ev.errores.filter((x) => x.pasoId !== p.pasoId);
        toast(`Paso ${p.pasoId} eliminado`, 'ok');
        vistaMatriz(ev);
      } catch (err) { toast(err.message, 'err'); }
    } else if (b.dataset.delError) {
      const x = ev.errores.find((y) => y.id === Number(b.dataset.delError));
      if (!(await confirmar(`¿Eliminar el error ${esc(x.errorId)}?`, `“${esc(x.descripcion)}”`))) return;
      try {
        await API.eliminarError(id, x.id);
        ev.errores = ev.errores.filter((y) => y.id !== x.id);
        toast(`Error ${x.errorId} eliminado`, 'ok');
        vistaMatriz(ev);
      } catch (err) { toast(err.message, 'err'); }
    } else if (b.id === 'btn-faseb') {
      try {
        if (ev.estado !== 'completada') await API.estado(id, 'fase_b');
        go(`#/eval/${id}/fase-b`);
      } catch (err) { toast(err.message, 'err'); }
    }
  };
}

/** Aviso con el resumen de la última generación (solo justo después de generar). */
function resumenGeneracion(id) {
  const g = ultimaGeneracion.get(id);
  if (!g || !g.resumen) return '';
  const r = g.resumen;
  const codigos = Object.entries(r.codigos || {}).map(([c, n]) => `${sherpaBadge(c)}<small class="muted">×${n}</small>`).join(' ');
  const mecs = Object.entries(r.mecanismos || {}).map(([m, n]) => `${mecBadge(m)}<small class="muted">×${n}</small>`).join(' ');
  const adv = g.advertencias || [];
  return `
    <div class="notice ${adv.length ? 'notice-warn' : 'notice-info'}">${icon(adv.length ? 'alert' : 'checkCircle')}
      <div style="flex:1">
        <strong>Matriz generada:</strong> ${r.tareas} tareas · ${r.pasos} pasos · ${r.errores} errores · ${r.erroresEnCadena} en cadenas (${r.porcentajeEnCadena}%)
        ${g.truncado ? `<br>Se enviaron ${g.caracteresEnviados.toLocaleString()} de ${g.caracteresDocumento.toLocaleString()} caracteres del documento (límite Groq:MaxInputChars).` : ''}
        <div class="gen-summary">${codigos}</div>
        <div class="gen-summary">${mecs}</div>
        ${adv.length ? `<div style="margin-top:8px"><strong>${adv.length} corrección(es) de consistencia aplicadas:</strong>
          <ul class="gen-warnings">${adv.slice(0, 12).map((a) => `<li>${esc(a)}</li>`).join('')}${adv.length > 12 ? `<li>… y ${adv.length - 12} más</li>` : ''}</ul></div>`
          : '<div class="muted" style="margin-top:6px;font-size:.82rem">Referencias cruzadas validadas: todos los pasos, orígenes, derivados y puntos de recuperación existen.</div>'}
      </div>
      <button type="button" class="icon-btn" data-cerrar-resumen aria-label="Cerrar resumen">${icon('x')}</button>
    </div>`;
}

function editarPaso(ev, p) {
  const crear = !p;
  if (crear) {
    const ult = ev.pasos[ev.pasos.length - 1];
    const tid = ult?.tareaId || 'T1';
    const n = ev.pasos.filter((x) => x.tareaId === tid).length + 1;
    p = { tareaId: tid, tarea: ult?.tarea || '', pasoId: `${tid}-P${n}`, accion: '' };
  }
  modal({
    title: crear ? 'Agregar paso' : `Editar paso ${esc(p.pasoId)}`,
    body: `
      <div class="field-row">
        <div class="field"><label for="p-tid">ID de tarea</label><input type="text" id="p-tid" value="${esc(p.tareaId)}"></div>
        <div class="field"><label for="p-pid">ID de paso <span class="req">*</span></label><input type="text" id="p-pid" data-required value="${esc(p.pasoId)}"></div>
      </div>
      <div class="field"><label for="p-tarea">Nombre de la tarea</label><input type="text" id="p-tarea" value="${esc(p.tarea)}"></div>
      <div class="field"><label for="p-acc">Acción del usuario <span class="req">*</span></label><textarea id="p-acc" rows="3" data-required>${esc(p.accion)}</textarea></div>
      ${crear ? '' : '<p class="muted" style="font-size:.8rem;margin:0">Si cambias el ID de paso, los errores asociados se actualizan automáticamente.</p>'}`,
    actions: [
      { label: 'Cancelar' },
      {
        label: crear ? `${icon('plus')} Agregar paso` : 'Guardar cambios', primary: true,
        onClick: async (w) => {
          if (!validar(w)) return false;
          const nuevo = { ...p, tareaId: $('#p-tid', w).value.trim(), pasoId: $('#p-pid', w).value.trim(), tarea: $('#p-tarea', w).value.trim(), accion: $('#p-acc', w).value.trim() };
          if (crear) {
            try {
              ev.pasos.push(await API.crearPaso(ev.id, nuevo));
              toast(`Paso ${nuevo.pasoId} agregado`, 'ok');
              vistaMatriz(ev);
              return true;
            } catch (err) { toast(err.message, 'err'); return false; }
          }
          try {
            await API.guardarPaso(ev.id, nuevo);
            if (nuevo.pasoId !== p.pasoId) ev.errores.filter((x) => x.pasoId === p.pasoId).forEach((x) => { x.pasoId = nuevo.pasoId; });
            Object.assign(p, nuevo);
            toast(`Paso ${p.pasoId} guardado`, 'ok');
            vistaMatriz(ev);
            return true;
          } catch (err) { toast(err.message, 'err'); return false; }
        },
      },
    ],
  });
}

function editarError(ev, e) {
  const crear = !e;
  if (crear) e = { id: 0, errorId: '', pasoId: ev.pasos[0]?.pasoId || '', codigoSherpa: 'A1', mecanismo: 'skill', descripcion: '', consecuencia: '', origenId: null, derivadoIds: null, puntoRecuperacion: null };
  const pasoIds = [...new Set([e.pasoId, ...ev.pasos.map((p) => p.pasoId)])].filter(Boolean);
  const codigos = Object.keys(SHERPA);
  if (e.codigoSherpa && !codigos.includes(e.codigoSherpa)) codigos.unshift(e.codigoSherpa);
  const mecs = Object.keys(MECANISMOS);
  if (e.mecanismo && !mecs.includes(e.mecanismo)) mecs.unshift(e.mecanismo);
  const otros = ev.errores.filter((x) => x.id !== e.id).map((x) => x.errorId);

  modal({
    title: crear ? 'Agregar error' : `Editar error ${esc(e.errorId)}`,
    size: 'lg',
    body: `
      ${crear ? `<div class="field"><label for="e-id">ID del error</label><input type="text" id="e-id" placeholder="Automático (siguiente E###)"></div>` : ''}
      <div class="field-row">
        <div class="field"><label for="e-paso">Paso</label>
          <select id="e-paso">${pasoIds.map((p) => `<option value="${esc(p)}" ${p === e.pasoId ? 'selected' : ''}>${esc(p)}${ev.pasos.find((x) => x.pasoId === p) ? ' — ' + esc(ev.pasos.find((x) => x.pasoId === p).accion.slice(0, 60)) : ''}</option>`).join('')}</select></div>
        <div class="field-row" style="gap:12px">
          <div class="field"><label for="e-cod">Código SHERPA</label>
            <select id="e-cod">${codigos.map((c) => `<option value="${esc(c)}" ${c === e.codigoSherpa ? 'selected' : ''}>${esc(c)}${SHERPA[c] ? ' – ' + SHERPA[c] : ''}</option>`).join('')}</select></div>
          <div class="field"><label for="e-mec">Mecanismo</label>
            <select id="e-mec">${mecs.map((m) => `<option value="${esc(m)}" ${m === e.mecanismo ? 'selected' : ''}>${esc(MECANISMOS[m]?.label || m)}</option>`).join('')}</select></div>
        </div>
      </div>
      <div class="field"><label for="e-desc">Descripción del error <span class="req">*</span></label><textarea id="e-desc" rows="2" data-required>${esc(e.descripcion)}</textarea></div>
      <div class="field"><label for="e-cons">Consecuencia</label><textarea id="e-cons" rows="2">${esc(e.consecuencia)}</textarea></div>
      <datalist id="dl-errores">${otros.map((x) => `<option value="${esc(x)}">`).join('')}</datalist>
      <datalist id="dl-pasos">${ev.pasos.map((p) => `<option value="${esc(p.pasoId)}">`).join('')}</datalist>
      <div class="field-row" style="grid-template-columns:1fr 1fr 1fr">
        <div class="field"><label for="e-ori">Origen</label><input type="text" id="e-ori" list="dl-errores" value="${esc(e.origenId || '')}" placeholder="p. ej. E001"></div>
        <div class="field"><label for="e-der">Derivados</label><input type="text" id="e-der" value="${esc(e.derivadoIds || '')}" placeholder="E003, E005"></div>
        <div class="field"><label for="e-rec">Punto de recuperación</label><input type="text" id="e-rec" list="dl-pasos" value="${esc(e.puntoRecuperacion || '')}" placeholder="T1-P4"></div>
      </div>`,
    actions: [
      { label: 'Cancelar' },
      {
        label: crear ? `${icon('plus')} Agregar error` : 'Guardar cambios', primary: true,
        onClick: async (w) => {
          if (!validar(w)) return false;
          const v = (sel) => $(sel, w).value.trim();
          const nuevo = {
            ...e, pasoId: v('#e-paso'), codigoSherpa: v('#e-cod'), mecanismo: v('#e-mec'), descripcion: v('#e-desc'), consecuencia: v('#e-cons'),
            origenId: v('#e-ori') || null, derivadoIds: v('#e-der') || null, puntoRecuperacion: v('#e-rec') || null,
          };
          if (crear) {
            try {
              const r = await API.crearError(ev.id, nuevo, v('#e-id'));
              ev.errores.push(r);
              toast(`Error ${r.errorId} agregado`, 'ok');
              vistaMatriz(ev);
              return true;
            } catch (err) { toast(err.message, 'err'); return false; }
          }
          try {
            const r = await API.guardarError(ev.id, nuevo);
            Object.assign(e, r);
            toast(`Error ${e.errorId} guardado`, 'ok');
            vistaMatriz(ev);
            return true;
          } catch (err) { toast(err.message, 'err'); return false; }
        },
      },
    ],
  });
}

/* =========================================================
   Pantalla 5: Fase B — Q1–Q6
   ========================================================= */

function vistaFaseB(ev) {
  const id = ev.id;
  const errores = ev.errores;
  crumbsEval(ev, 'fase-b');
  if (!errores.length) {
    view.innerHTML = encabezado(ev, 'fase-b') + estadoVacio('clipboard', 'No hay errores en la matriz', 'Genera la matriz en la Fase A antes de responder Q1–Q6.', `<a class="btn" href="#/eval/${id}/documento">Ir a Fase A</a>`);
    return;
  }
  const pasos = Object.fromEntries(ev.pasos.map((p) => [p.pasoId, p]));
  const claveIdx = `faseb-idx-${id}`;
  let idx;
  if (store.get(claveIdx) === null) { const p = errores.findIndex((e) => !respondido(e)); idx = p < 0 ? 0 : p; }
  else idx = Math.min(Math.max(0, Number(store.get(claveIdx)) || 0), errores.length - 1);
  const comentariosAbiertos = new Set();

  view.innerHTML = `
    ${encabezado(ev, 'fase-b')}
    <div class="panel" style="padding:18px 22px">
      <div class="fb-top">
        <div class="grow">
          <div class="pos" id="fb-pos"></div>
          <div class="progress"><div id="fb-bar"></div></div>
        </div>
        <button class="btn btn-secondary btn-sm drawer-toggle" id="btn-drawer">${icon('list')} Lista de errores</button>
        <button class="btn" id="btn-calcular">${icon('calc')} Calcular resultados</button>
      </div>
    </div>
    <div class="fb-layout">
      <section class="panel fb-card" id="fb-card"></section>
      <aside class="panel drawer" id="fb-drawer">
        <div class="drawer-head"><span class="label" style="margin:0">Errores (${errores.length})</span>
          <button class="icon-btn drawer-close" id="drawer-close" aria-label="Cerrar lista">${icon('x')}</button></div>
        <div class="drawer-list" id="fb-lista"></div>
      </aside>
    </div>`;

  /* --- Autoguardado: cola secuencial para conservar el orden de escritura --- */
  let cola = Promise.resolve();
  let enVuelo = 0;
  const timers = {};
  function guardar(e, { aviso = false } = {}) {
    clearTimeout(timers[e.id]);
    delete timers[e.id];
    enVuelo++;
    saveInd('saving');
    const copia = { ...e };
    cola = cola.then(() => API.guardarError(id, copia))
      .then(() => {
        if (--enVuelo === 0) saveInd('ok');
        if (aviso) toast(`Respuesta guardada · ${copia.errorId}`, 'ok', { key: 'save', ms: 1800 });
      })
      .catch((err) => { enVuelo--; saveInd('err'); toast(err.message, 'err'); });
    return cola;
  }
  function guardarDiferido(e) {
    clearTimeout(timers[e.id]);
    saveInd('editing');
    timers[e.id] = setTimeout(() => guardar(e), 700);
  }

  function renderProgreso() {
    const hechos = errores.filter(respondido).length;
    $('#fb-bar').style.width = `${(hechos / errores.length) * 100}%`;
    $('#fb-pos').innerHTML = `Error ${idx + 1} de ${errores.length}<small>${hechos}/${errores.length} respondidos</small>`;
    const btn = $('#btn-calcular');
    btn.disabled = hechos < errores.length;
    if (btn.disabled) btn.dataset.tip = `Faltan ${errores.length - hechos} error(es) por responder`; else delete btn.dataset.tip;
  }

  function renderLista() {
    $('#fb-lista').innerHTML = errores.map((e, i) => {
      const st = respondido(e) ? 'done' : parcial(e) ? 'partial' : '';
      return `<div class="err-item ${i === idx ? 'active' : ''}" data-i="${i}" title="${esc(e.descripcion)}">
        <span class="st ${st}">${st === 'done' ? icon('check') : ''}</span>
        <span class="mono">${esc(e.errorId)}</span>
        <span class="txt">${esc(e.descripcion)}</span>
        ${respondido(e) && sinProteccion(e) ? '<span class="flag" data-tip="Sin protección"></span>' : ''}
      </div>`;
    }).join('');
    $('#fb-lista .active')?.scrollIntoView({ block: 'nearest' });
  }

  const seg = (k, val, opciones, disabled) => `
    <div class="seg" data-k="${k}" role="group">
      ${opciones.map(([v, label]) => `<button type="button" data-v="${v}" class="v-${v} ${String(val) === v ? 'on' : ''}" ${disabled || v === 'null' ? 'disabled' : ''} aria-pressed="${String(val) === v}">${label}</button>`).join('')}
    </div>`;

  function renderTarjeta(animar = false) {
    const e = errores[idx];
    const paso = pasos[e.pasoId];
    const sp = sinProteccion(e);
    const crit = criticidad(e.probabilidad, e.severidad);
    crumbsEval(ev, 'fase-b', `Error ${e.errorId}`);

    const card = $('#fb-card');
    card.classList.remove('fb-anim');
    if (animar) { void card.offsetWidth; card.classList.add('fb-anim'); }
    card.innerHTML = `
      <div class="fb-card-head">
        ${sherpaBadge(e.codigoSherpa)}
        <h2>Error <span class="mono" style="font-size:1em">${esc(e.errorId)}</span></h2>
        <span class="badge b-grey mono" ${paso ? `data-tip="${esc(paso.accion)}"` : ''}>${esc(e.pasoId)}</span>
        <span class="grow"></span>
        ${respondido(e) ? `<span class="badge ${sp ? 'b-red' : 'b-green'}">${sp ? 'Sin protección' : 'Respondido'}</span>` : parcial(e) ? '<span class="badge b-orange">Incompleto</span>' : '<span class="badge b-grey">Pendiente</span>'}
      </div>
      <div class="err-detail">
        ${paso ? `<div><div class="label">Paso ${esc(paso.pasoId)} · ${esc(paso.tareaId)} ${esc(paso.tarea)}</div><div class="val">${esc(paso.accion)}</div></div>` : ''}
        <div><div class="label">Error</div><div class="val">${esc(e.descripcion)}</div></div>
        <div><div class="label">Consecuencia</div><div class="val">${esc(e.consecuencia || '—')}</div></div>
        <div class="row">
          <span class="label" style="margin:0">Mecanismo</span>${mecBadge(e.mecanismo)}
          <span class="badge b-grey" data-tip="${esc(SHERPA[e.codigoSherpa] || '')}">${esc(FAMILIAS[(e.codigoSherpa || '')[0]]?.nombre || 'SHERPA')}</span>
          ${e.origenId || e.derivadoIds ? `<span class="label" style="margin:0 0 0 8px">Cadena</span><span class="mono">${e.origenId ? `${esc(e.origenId)} → ` : ''}<strong>${esc(e.errorId)}</strong>${e.derivadoIds ? ` → ${esc(e.derivadoIds)}` : ''}</span>` : ''}
          ${e.puntoRecuperacion ? `<span class="badge b-cyan" data-tip="Punto de recuperación: ${esc(pasos[e.puntoRecuperacion]?.accion || e.puntoRecuperacion)}">${icon('refresh')} ${esc(e.puntoRecuperacion)}</span>` : ''}
        </div>
      </div>

      ${PREGUNTAS.map((q) => {
        const dep = q.parent && e[q.parent] !== true;
        const opciones = q.parent ? [['true', 'Sí'], ['false', 'No'], ['null', 'N/A']] : [['true', 'Sí'], ['false', 'No']];
        const val = q.parent && dep ? 'null' : String(e[q.k]);
        const ck = 'comentario' + q.n;
        const abierto = !!e[ck] || comentariosAbiertos.has(`${e.id}-${q.n}`);
        return `
          <div class="q ${dep ? 'dep-off' : ''}">
            <div class="q-head">
              <div class="q-title"><span class="q-num">${q.n}</span>${q.t}<span class="q-info" data-tip="${esc(q.tip)}" tabindex="0">${icon('help')}</span></div>
              ${seg(q.k, val, opciones, dep)}
            </div>
            ${dep ? `<div class="q-note">No aplica: requiere ${q.parent.toUpperCase()} = Sí.</div>`
              : abierto ? `<div class="q-comment"><textarea data-c="${ck}" rows="2" placeholder="Comentario / evidencia (opcional)">${esc(e[ck] || '')}</textarea></div>`
              : `<div class="q-comment"><button type="button" class="link-btn" data-open-c="${q.n}">${icon('message')} Agregar comentario</button></div>`}
          </div>`;
      }).join('')}

      ${sp ? `
        <div class="crit-box">
          <h3>${icon('alert')} Error sin protección — criticidad</h3>
          <p class="muted" style="margin:0;font-size:.85rem">${[e.q1 === true && e.q2 === false ? 'Q1 = Sí y Q2 = No (sin protección preventiva)' : '', e.q5 === true && e.q6 === false ? 'Q5 = Sí y Q6 = No (sin recuperación)' : ''].filter(Boolean).join(' · ')}</p>
          <div class="crit-grid">
            <div><span class="label">Probabilidad</span>${seg('probabilidad', e.probabilidad, NIVELES.map((n) => [n, n]), false)}</div>
            <div><span class="label">Severidad</span>${seg('severidad', e.severidad, NIVELES.map((n) => [n, n]), false)}</div>
            <div class="crit-result"><span class="label">Criticidad</span>${crit ? critBadge(crit) : '<span class="muted" style="font-size:.85rem">Asigna probabilidad y severidad</span>'}</div>
          </div>
        </div>` : ''}

      <div class="fb-nav">
        <button class="btn btn-secondary" id="btn-prev" ${idx === 0 ? 'disabled' : ''}>${icon('left')} Anterior</button>
        <span class="kbd-hint">Usa <kbd>←</kbd> <kbd>→</kbd> para navegar</span>
        <button class="btn" id="btn-next" ${idx === errores.length - 1 ? 'disabled' : ''}>Siguiente ${icon('right')}</button>
      </div>`;
  }

  function irA(i) {
    if (i < 0 || i >= errores.length || i === idx) return;
    const e = errores[idx];
    if (timers[e.id]) guardar(e); // no perder un comentario a medio escribir
    idx = i;
    store.set(claveIdx, String(i));
    document.body.classList.remove('drawer-open');
    renderLista();
    renderTarjeta(true);
    renderProgreso();
    $('#fb-card').scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }

  $('#fb-card').addEventListener('click', (ev2) => {
    if (ev2.target.closest('#btn-prev')) return irA(idx - 1);
    if (ev2.target.closest('#btn-next')) return irA(idx + 1);
    const oc = ev2.target.closest('[data-open-c]');
    if (oc) {
      comentariosAbiertos.add(`${errores[idx].id}-${oc.dataset.openC}`);
      renderTarjeta();
      $(`#fb-card textarea[data-c="comentario${oc.dataset.openC}"]`)?.focus();
      return;
    }
    const b = ev2.target.closest('.seg button');
    if (!b || b.disabled) return;
    const k = b.closest('.seg').dataset.k;
    const e = errores[idx];
    const raw = b.dataset.v;
    e[k] = raw === 'true' ? true : raw === 'false' ? false : raw === 'null' ? null : raw;
    normalizar(e);
    guardar(e, { aviso: true });
    renderTarjeta();
    renderLista();
    renderProgreso();
  });

  $('#fb-card').addEventListener('input', (ev2) => {
    const c = ev2.target.dataset.c;
    if (!c) return;
    errores[idx][c] = ev2.target.value;
    guardarDiferido(errores[idx]);
  });

  $('#fb-lista').addEventListener('click', (ev2) => {
    const l = ev2.target.closest('[data-i]');
    if (l) irA(Number(l.dataset.i));
  });
  $('#btn-drawer').onclick = () => document.body.classList.add('drawer-open');
  $('#drawer-close').onclick = () => document.body.classList.remove('drawer-open');

  keyHandler = (k) => {
    if (k.key === 'ArrowRight') { k.preventDefault(); irA(idx + 1); }
    if (k.key === 'ArrowLeft') { k.preventDefault(); irA(idx - 1); }
  };

  $('#btn-calcular').addEventListener('click', async () => {
    loading(true, 'Calculando medidas…', 'UEp-1-G, UEp-2-S, UEp-3-S y nivel de protección');
    try {
      errores.filter((e) => timers[e.id]).forEach((e) => guardar(e));
      await cola;
      await API.calcular(id);
      toast('Resultados calculados', 'ok');
      go(`#/eval/${id}/resultados`);
    } catch (err) {
      toast(err.message, 'err', { ms: 7000 });
    } finally {
      loading(false);
    }
  });

  renderLista();
  renderTarjeta(true);
  renderProgreso();
}

/* =========================================================
   Pantalla 6: Resultados / reporte
   ========================================================= */

function anillo(v) {
  const C = 2 * Math.PI * 52;
  const off = v == null ? C : C * (1 - Math.max(0, Math.min(1, v)));
  return `<svg viewBox="0 0 120 120">
      <circle class="track" cx="60" cy="60" r="52" fill="none" stroke-width="11"/>
      ${v == null ? '' : `<circle class="bar" cx="60" cy="60" r="52" fill="none" stroke-width="11" stroke-linecap="round" stroke-dasharray="${C}" stroke-dashoffset="${C}" data-off="${off}"/>`}
    </svg>`;
}

async function vistaResultados(id, vigente) {
  const rep = await API.reporte(id);
  if (!vigente()) return;
  const ev = { ...rep.evaluacion, pasos: rep.pasos, errores: rep.errores };
  crumbsEval(ev, 'resultados');
  const r = rep.resultado;
  const medidas = [r.uEp1G, r.uEp2S, r.uEp3S];
  const nivel = r.nivelProteccion;
  const conteo = NIVELES.map((p) => NIVELES.map((s) => rep.sinProteccion.filter((e) => e.probabilidad === p && e.severidad === s).length));

  const metrica = (m, i) => `
    <div class="metric">
      <div class="ring">${anillo(m.aplicable ? m.valor : null)}
        <div class="val ${m.aplicable ? '' : 'na'}">${m.aplicable ? fmtNum(m.valor) : 'No<br>aplicable'}</div></div>
      <div>
        <div class="code">${m.codigo}</div>
        <div class="name">${m.nombre}</div>
        <div class="formula">A<sub>${i + 1}</sub>/B<sub>${i + 1}</sub> = ${m.a}/${m.b}${m.aplicable ? ` = ${fmtNum(m.valor)}` : ''}
          <small>${m.aplicable ? `${fmtPct(m.valor)} de los errores aplicables` : 'B = 0 · no entra en el promedio'}</small></div>
      </div>
    </div>`;

  view.innerHTML = `
    ${encabezado(ev, 'resultados')}
    ${ev.estado !== 'completada' ? `<div class="notice notice-warn">${icon('alert')}<div>Resultados preliminares: la evaluación aún no se ha calculado. <a href="#/eval/${id}/fase-b">Ir a Fase B</a></div></div>` : ''}

    <div class="page-head no-print" style="margin-bottom:16px">
      <h2>Reporte de evaluación</h2>
      <div class="result-actions">
        <a class="btn btn-secondary btn-sm" href="#/eval/${id}/fase-b">${icon('edit')} Editar respuestas</a>
        <button class="btn btn-secondary btn-sm" id="btn-json">${icon('download')} Descargar JSON</button>
        <button class="btn btn-sm" id="btn-print">${icon('print')} Imprimir reporte</button>
      </div>
    </div>

    <div class="metrics">${medidas.map(metrica).join('')}</div>

    <div class="summary-row">
      <div class="panel summary" style="margin:0">
        <div class="summary-main">
          <div>
            <div class="label">Nivel de protección</div>
            <div class="nivel-badge ${NIVEL_CLS[nivel] || 'b-grey'}">${esc(nivel)}</div>
          </div>
          <div>
            <div class="label">Promedio general</div>
            <div class="prom-val">${fmtNum(r.promedioGeneral)}</div>
            <small class="muted">${medidas.filter((m) => m.aplicable).length} de 3 medidas aplicables</small>
          </div>
        </div>
        <div class="stats">
          <div class="stat"><b>${r.totalErrores}</b><span>Errores</span></div>
          <div class="stat"><b>${r.sinProteccion}</b><span>Sin protección</span></div>
          <div class="stat"><b style="color:var(--red)">${r.criticidadAlta}</b><span>Crit. alta</span></div>
          <div class="stat"><b style="color:var(--orange)">${r.criticidadMedia}</b><span>Crit. media</span></div>
          <div class="stat"><b style="color:var(--green)">${r.criticidadBaja}</b><span>Crit. baja</span></div>
        </div>
        <p class="footnote" style="margin:0">Bajo: existe un error sin protección de criticidad alta · Medio: la máxima es media · Alto: solo baja · Muy alto: todos protegidos.</p>
      </div>
      <div class="panel" style="margin:0">
        <div class="panel-head" style="margin-bottom:12px"><h2>Matriz de criticidad</h2><span class="count">${r.sinProteccion} sin protección</span></div>
        <div class="cmatrix">
          <div class="hd">P \\ S</div>${NIVELES.map((n) => `<div class="hd">${n}</div>`).join('')}
          ${NIVELES.map((p, i) => `<div class="hd">${p}</div>${NIVELES.map((s, j) => `
            <div class="cell c-${MATRIZ_CRIT[i][j]} ${conteo[i][j] ? '' : 'zero'}" data-tip="Probabilidad ${p} × Severidad ${s} → ${MATRIZ_CRIT[i][j]} · ${conteo[i][j]} error(es)">${conteo[i][j]}<small>${MATRIZ_CRIT[i][j]}</small></div>`).join('')}`).join('')}
        </div>
        <div class="cmatrix-axis">Filas: probabilidad · Columnas: severidad</div>
      </div>
    </div>

    <div class="panel">
      <div class="panel-head"><h2>Errores sin protección <span class="count">${rep.sinProteccion.length}</span></h2></div>
      ${rep.sinProteccion.length ? `<div class="table-wrap"><table>
        <thead><tr><th>ID</th><th>Paso</th><th>Código</th><th>Error</th><th>Motivo</th><th>Prob.</th><th>Sev.</th><th>Criticidad</th></tr></thead>
        <tbody>${rep.sinProteccion.map((e) => `
          <tr><td class="mono"><strong>${esc(e.errorId)}</strong></td><td class="mono"><span ${e.accion ? `data-tip="${esc(e.accion)}"` : ''}>${esc(e.pasoId)}</span></td>
            <td>${sherpaBadge(e.codigoSherpa)}</td><td class="wrap">${esc(e.descripcion)}</td><td class="muted" style="font-size:.82rem">${esc(e.motivo)}</td>
            <td>${esc(e.probabilidad || '—')}</td><td>${esc(e.severidad || '—')}</td><td>${critBadge(e.criticidad)}</td></tr>`).join('')}
        </tbody></table></div>` : `<div class="empty-inline" style="color:var(--green)">${icon('checkCircle')} Todos los errores tienen protección.</div>`}
    </div>

    <div class="panel">
      <div class="panel-head"><h2>Cadenas de error <span class="count">${rep.cadenas.length}</span></h2></div>
      ${rep.cadenas.length ? `<div class="table-wrap"><table>
        <thead><tr><th>Cadena</th><th>Puntos de recuperación</th><th>Criticidad máxima</th></tr></thead>
        <tbody>${rep.cadenas.map((c) => `
          <tr><td><div class="chain">${c.errorIds.map((x) => `<span class="badge b-purple mono">${esc(x)}</span>`).join('<span class="arrow">→</span>')}</div></td>
            <td class="mono">${esc(c.puntosRecuperacion.join(', ') || '—')}</td>
            <td>${c.criticidadMaxima ? critBadge(c.criticidadMaxima) : '<span class="badge b-green">Protegida</span>'}</td></tr>`).join('')}
        </tbody></table></div>` : '<div class="empty-inline">No se registraron cadenas de error.</div>'}
    </div>

    <div class="panel">
      <div class="panel-head">
        <h2>Detalle de errores y respuestas Q1–Q6 <span class="count">${rep.errores.length}</span></h2>
        <button class="btn btn-secondary btn-sm no-print" id="btn-toggle-tabla">Mostrar tabla completa</button>
      </div>
      <div class="collapsible hidden" id="tabla-completa">
        <div class="table-wrap"><table>
          <thead><tr><th>ID</th><th>Paso</th><th>Código</th><th>Error</th>${PREGUNTAS.map((q) => `<th class="center"><span data-tip="${esc(q.t)}">${q.n}</span></th>`).join('')}<th>Criticidad</th></tr></thead>
          <tbody>${rep.errores.map((e) => `
            <tr><td class="mono"><strong>${esc(e.errorId)}</strong></td><td class="mono">${esc(e.pasoId)}</td><td>${sherpaBadge(e.codigoSherpa)}</td>
              <td class="wrap">${esc(e.descripcion)}${PREGUNTAS.filter((q) => e['comentario' + q.n]).map((q) => `<span class="comment-line"><strong>${q.n}:</strong> ${esc(e['comentario' + q.n])}</span>`).join('')}</td>
              ${PREGUNTAS.map((q) => `<td class="center">${siNo(e[q.k])}</td>`).join('')}
              <td>${critBadge(e.criticidad)}</td></tr>`).join('')}
          </tbody></table></div>
        <p class="footnote">${PREGUNTAS.map((q) => `<strong>${q.n}</strong> ${esc(q.t)}`).join(' · ')}</p>
      </div>
    </div>

    <p class="footnote">Reporte generado el ${fmtFechaHora(rep.generado)} · ISO/IEC 25023 §8.5.4 · Taxonomía SHERPA (Embrey, 1986)</p>`;

  // Animación de los anillos
  requestAnimationFrame(() => requestAnimationFrame(() => {
    $$('.ring .bar').forEach((c) => { c.style.strokeDashoffset = c.dataset.off; });
  }));

  $('#btn-toggle-tabla').onclick = (e) => {
    const t = $('#tabla-completa');
    t.classList.toggle('hidden');
    e.currentTarget.textContent = t.classList.contains('hidden') ? 'Mostrar tabla completa' : 'Ocultar tabla';
  };
  $('#btn-print').onclick = () => window.print();
  $('#btn-json').onclick = () => {
    const blob = new Blob([JSON.stringify(rep, null, 2)], { type: 'application/json' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `reporte-${(ev.nombre || 'evaluacion').replace(/[^\w-]+/g, '_')}-${id}.json`;
    a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 1000);
    toast('Reporte JSON descargado', 'ok');
  };
}

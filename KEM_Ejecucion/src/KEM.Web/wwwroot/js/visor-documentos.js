// Visor documental de KEM (presentación únicamente). Migrado del visor de los prototipos L_M1 y AR_M1:
// PDF con PDF.js 5.6.205 (lienzo + capa de texto + resaltado), Word (.docx) con JSZip 3.10.1 y un renderizador OOXML,
// y TXT/Markdown en secciones de ~2500 caracteres. Búsqueda insensible a mayúsculas, tildes y espacios repetidos.
// Ningún cálculo de métricas se realiza aquí; el documento se obtiene del servidor de KEM (mismo origen).
'use strict';

const estado = { url: null, nombre: '', pages: [], words: null, pdf: null, page: 0, query: '', matches: [], active: -1, vista: null };
let pdfLibraryPromise = null, jszipPromise = null, paintRevision = 0, displayedPdfPage = null, resizeHook = false;

const element = (tag, text, className) => {
  const node = document.createElement(tag);
  if (text !== undefined) node.textContent = text;
  if (className) node.className = className;
  return node;
};
const normalize = value => value.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();

function pdfLibrary() {
  if (!pdfLibraryPromise) {
    pdfLibraryPromise = import(new URL('lib/pdfjs/pdf.min.mjs', document.baseURI).href).then(pdf => {
      pdf.GlobalWorkerOptions.workerSrc = new URL('lib/pdfjs/pdf.worker.min.mjs', document.baseURI).href;
      return pdf;
    });
  }
  return pdfLibraryPromise;
}

function zipLibrary() {
  if (window.JSZip) return Promise.resolve(window.JSZip);
  if (!jszipPromise) {
    jszipPromise = new Promise((resolve, reject) => {
      const script = document.createElement('script');
      script.src = new URL('lib/jszip/jszip.min.js', document.baseURI).href;
      script.onload = () => resolve(window.JSZip);
      script.onerror = () => reject(new Error('No se pudo cargar JSZip.'));
      document.head.append(script);
    });
  }
  return jszipPromise;
}

function textSections(text) {
  return text.split(/\f|\r?\n/).reduce((sections, line) => {
    const index = sections.length - 1;
    if (sections[index].length > 2500) sections.push(line);
    else sections[index] += (sections[index] ? '\n' : '') + line;
    return sections;
  }, ['']);
}

function pdfTextRuns(items) {
  let text = '';
  const runs = [];
  for (const item of items) {
    if (typeof item.str !== 'string') continue;
    const start = text.length;
    text += item.str;
    runs.push({ start, end: text.length });
    if (item.hasEOL) text += '\n';
  }
  return { text, runs };
}

async function readDocument(buffer, ext) {
  if (ext === '.pdf') {
    const library = await pdfLibrary();
    const task = library.getDocument({ data: new Uint8Array(buffer), isEvalSupported: false, useWasm: false });
    try {
      const pdf = await task.promise;
      const pages = [];
      for (let number = 1; number <= pdf.numPages; number++) {
        const data = await (await pdf.getPage(number)).getTextContent();
        pages.push(pdfTextRuns(data.items).text);
      }
      return { pages, pdf, words: null };
    } catch (error) { await task.destroy(); throw error; }
  }
  if (ext === '.docx') return renderWord(buffer);
  return { pages: textSections(new TextDecoder('utf-8').decode(buffer)), pdf: null, words: null };
}

// ───────────── Renderizador Word (OOXML) del prototipo ─────────────
const wordNamespace = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main';
const relationshipNamespace = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships';
const wordChild = (node, name) => Array.from(node?.children || []).find(child => child.namespaceURI === wordNamespace && child.localName === name);
const wordAttribute = (node, name) => node?.getAttributeNS(wordNamespace, name);
const wordValue = (node, name) => wordAttribute(wordChild(node, name), 'val');

async function wordPart(zip, path) {
  const entry = zip.file(path);
  if (!entry) return null;
  return new DOMParser().parseFromString(await entry.async('string'), 'application/xml');
}
function wordColor(value) { return /^[a-f\d]{6}$/i.test(value || '') ? '#' + value : ''; }
function wordLength(value, pointsPerUnit) {
  return value !== null && value !== undefined && /^-?\d+(?:\.\d+)?$/.test(value) ? Number(value) * pointsPerUnit + 'pt' : '';
}
function wordToggle(node, name) {
  const prop = wordChild(node, name);
  return prop ? !/^(0|false|off)$/i.test(wordAttribute(prop, 'val') || '1') : undefined;
}
function applyRunStyle(target, properties) {
  if (!properties) return;
  const style = target.style;
  const font = wordAttribute(wordChild(properties, 'rFonts'), 'ascii') || wordAttribute(wordChild(properties, 'rFonts'), 'hAnsi');
  if (font && /^[\p{L}\p{N} ._-]+$/u.test(font)) style.fontFamily = '"' + font + '", Calibri, Arial, sans-serif';
  const size = wordLength(wordValue(properties, 'sz'), .5);
  if (size) style.fontSize = size;
  const color = wordColor(wordValue(properties, 'color'));
  if (color) style.color = color;
  const bold = wordToggle(properties, 'b'), italic = wordToggle(properties, 'i');
  if (bold !== undefined) style.fontWeight = bold ? 'bold' : 'normal';
  if (italic !== undefined) style.fontStyle = italic ? 'italic' : 'normal';
  const underline = wordValue(properties, 'u'), strike = wordToggle(properties, 'strike');
  if (underline !== undefined || strike !== undefined) {
    const current = style.textDecorationLine.split(' ');
    const decorated = underline ? underline !== 'none' : current.includes('underline');
    const crossed = strike ?? current.includes('line-through');
    style.textDecorationLine = [decorated ? 'underline' : '', crossed ? 'line-through' : ''].filter(Boolean).join(' ') || 'none';
  }
  const vertical = wordValue(properties, 'vertAlign');
  if (vertical === 'superscript' || vertical === 'subscript') {
    style.verticalAlign = vertical === 'superscript' ? 'super' : 'sub';
    if (!size) style.fontSize = '.75em';
  }
  const shading = wordColor(wordAttribute(wordChild(properties, 'shd'), 'fill'));
  if (shading) style.backgroundColor = shading;
}
function applyParagraphStyle(target, properties) {
  if (!properties) return;
  const style = target.style;
  const align = wordValue(properties, 'jc');
  if (align && ['left', 'center', 'right', 'both', 'justify', 'start', 'end'].includes(align)) style.textAlign = align === 'both' ? 'justify' : align;
  const spacing = wordChild(properties, 'spacing');
  const before = wordLength(wordAttribute(spacing, 'before'), .05);
  const after = wordLength(wordAttribute(spacing, 'after'), .05);
  const line = wordAttribute(spacing, 'line');
  if (before) style.marginTop = before;
  if (after) style.marginBottom = after;
  if (line && Number(line) > 0) style.lineHeight = wordAttribute(spacing, 'lineRule') === 'exact' ? wordLength(line, .05) : String(wordAttribute(spacing, 'lineRule') === 'atLeast' ? Math.max(1, Number(line) / 240) : Number(line) / 240);
  const indent = wordChild(properties, 'ind');
  const left = wordLength(wordAttribute(indent, 'left') || wordAttribute(indent, 'start'), .05);
  const right = wordLength(wordAttribute(indent, 'right') || wordAttribute(indent, 'end'), .05);
  if (left) style.marginInlineStart = left;
  if (right) style.marginInlineEnd = right;
  const first = wordLength(wordAttribute(indent, 'firstLine'), .05);
  const hanging = wordLength(wordAttribute(indent, 'hanging'), -.05);
  if (first || hanging) style.textIndent = first || hanging;
  const shading = wordColor(wordAttribute(wordChild(properties, 'shd'), 'fill'));
  if (shading) style.backgroundColor = shading;
}
function wordTextIndex(page) {
  let text = '';
  const runs = [];
  const walker = document.createTreeWalker(page, NodeFilter.SHOW_TEXT);
  let block = null;
  while (walker.nextNode()) {
    const node = walker.currentNode;
    const next = node.parentElement.closest('p,h1,h2,h3,h4,h5,h6,td,th');
    if (text && block !== next) text += '\n';
    block = next;
    const start = text.length;
    text += node.data;
    runs.push({ node, start, end: text.length });
  }
  return { text, runs };
}
async function renderWord(buffer) {
  const JSZip = await zipLibrary();
  const zip = await JSZip.loadAsync(buffer);
  const [doc, stylesDoc, numberingDoc, rels] = await Promise.all([
    wordPart(zip, 'word/document.xml'), wordPart(zip, 'word/styles.xml'),
    wordPart(zip, 'word/numbering.xml'), wordPart(zip, 'word/_rels/document.xml.rels')
  ]);
  const body = doc?.getElementsByTagNameNS(wordNamespace, 'body')[0];
  if (!body) throw new Error('No se encontró el contenido del documento Word.');
  const root = stylesDoc?.documentElement;
  const styles = new Map(Array.from(root?.children || [], item => [wordAttribute(item, 'styleId'), item]));
  const defaults = wordChild(root, 'docDefaults');
  const defaultRun = wordChild(wordChild(defaults, 'rPrDefault'), 'rPr');
  const defaultParagraph = wordChild(wordChild(defaults, 'pPrDefault'), 'pPr');
  const defaultParagraphStyle = Array.from(root?.children || []).find(item => wordAttribute(item, 'type') === 'paragraph' && wordAttribute(item, 'default') === '1');
  const levels = new Map(), instances = new Map(), counters = new Map();
  for (const node of numberingDoc?.documentElement?.children || []) {
    if (node.localName === 'abstractNum') levels.set(wordAttribute(node, 'abstractNumId'), new Map(
      Array.from(node.children).filter(item => item.localName === 'lvl').map(item => [wordAttribute(item, 'ilvl'), item])));
    if (node.localName === 'num') instances.set(wordAttribute(node, 'numId'), wordValue(node, 'abstractNumId'));
  }
  const relationships = new Map(Array.from(rels?.documentElement?.children || [])
    .filter(rel => rel.getAttribute('TargetMode') !== 'External')
    .map(rel => [rel.getAttribute('Id'), rel.getAttribute('Target')]));
  function inherited(style, seen = new Set()) {
    if (!style || seen.has(style)) return [];
    seen.add(style);
    return [...inherited(styles.get(wordValue(style, 'basedOn')), seen), style];
  }
  function listMarker(num, id, depth) {
    const level = levels.get(instances.get(id))?.get(depth);
    if (!level) return '•';
    if (wordValue(level, 'numFmt') === 'bullet') return '•';
    const key = id + ':' + depth;
    const current = (counters.get(key) ?? ((Number(wordValue(level, 'start')) || 1) - 1)) + 1;
    counters.set(key, current);
    return (wordValue(level, 'lvlText') || '%1.').replace(/%(\d+)/g, (_, number) => Number(number) - 1 === Number(depth) ? current : (counters.get(id + ':' + (Number(number) - 1)) || 1));
  }
  async function addImage(target, node) {
    const blip = node.getElementsByTagNameNS('http://schemas.openxmlformats.org/drawingml/2006/main', 'blip')[0];
    const source = relationships.get(blip?.getAttributeNS(relationshipNamespace, 'embed'));
    if (!source) return;
    const path = source.startsWith('/') ? source.slice(1) : 'word/' + source;
    const format = path.match(/\.(png|jpe?g|gif|webp)$/i)?.[1].toLowerCase();
    const binary = zip.file(path);
    if (!format || !binary) return;
    const img = element('img');
    img.src = 'data:image/' + (format === 'jpg' ? 'jpeg' : format) + ';base64,' + await binary.async('base64');
    const graphic = node.getElementsByTagNameNS('http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing', 'docPr')[0];
    img.alt = graphic?.getAttribute('descr') || '';
    const extent = node.getElementsByTagNameNS('http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing', 'extent')[0];
    const width = wordLength(extent?.getAttribute('cx'), 1 / 12700);
    if (width) img.style.width = width;
    target.append(img);
  }
  async function runs(parent, node) {
    for (const child of node.children) {
      switch (child.localName) {
        case 'r': {
          const span = element('span'), props = wordChild(child, 'rPr');
          for (const item of inherited(styles.get(wordValue(props, 'rStyle')))) applyRunStyle(span, wordChild(item, 'rPr'));
          applyRunStyle(span, props);
          await runs(span, child);
          parent.append(span);
          break;
        }
        case 't': parent.append(document.createTextNode(child.textContent)); break;
        case 'tab': parent.append(document.createTextNode('\t')); break;
        case 'br': if (wordAttribute(child, 'type') !== 'page') parent.append(element('br'), document.createTextNode('\n')); break;
        case 'cr': parent.append(element('br'), document.createTextNode('\n')); break;
        case 'drawing': await addImage(parent, child); break;
        case 'hyperlink': case 'smartTag': case 'ins': case 'sdt': case 'sdtContent': await runs(parent, child); break;
      }
    }
  }
  async function paragraph(node) {
    const props = wordChild(node, 'pPr');
    const id = wordValue(props, 'pStyle');
    const selected = styles.get(id) || defaultParagraphStyle;
    const chain = inherited(selected);
    const outline = wordValue(props, 'outlineLvl') ?? chain.map(item => wordValue(wordChild(item, 'pPr'), 'outlineLvl')).filter(value => value !== undefined && value !== null).at(-1);
    const heading = /^heading\s*([1-6])$/i.exec(wordValue(selected, 'name') || id || '');
    const level = heading ? Number(heading[1]) : (outline !== undefined && Number(outline) < 6 ? Number(outline) + 1 : 0);
    const target = element(level ? 'h' + level : 'p');
    applyRunStyle(target, defaultRun);
    applyParagraphStyle(target, defaultParagraph);
    for (const item of chain) {
      applyParagraphStyle(target, wordChild(item, 'pPr'));
      applyRunStyle(target, wordChild(item, 'rPr'));
    }
    applyParagraphStyle(target, props);
    const num = wordChild(props, 'numPr') || chain.map(item => wordChild(wordChild(item, 'pPr'), 'numPr')).filter(Boolean).at(-1);
    const numId = wordValue(num, 'numId');
    if (numId && numId !== '0') {
      const depth = wordValue(num, 'ilvl') || '0';
      target.classList.add('word-list-item');
      target.style.setProperty('--word-list-depth', Number(depth) || 0);
      target.append(element('span', listMarker(num, numId, depth) + ' ', 'word-list-marker'));
    }
    await runs(target, node);
    if (!target.textContent && !target.querySelector('img')) target.append(element('br'));
    return target;
  }
  async function table(node) {
    const target = element('table');
    const tbody = element('tbody');
    const rows = Array.from(node.children).filter(child => child.localName === 'tr');
    const colors = wordChild(wordChild(node, 'tblPr'), 'tblBorders');
    const line = wordColor(wordAttribute(wordChild(colors, 'insideH'), 'color'));
    if (line) target.style.setProperty('--word-table-line', line);
    for (const row of rows) {
      const rendered = element('tr');
      const header = wordToggle(wordChild(row, 'trPr'), 'tblHeader');
      for (const source of Array.from(row.children).filter(child => child.localName === 'tc')) {
        const cell = element(header ? 'th' : 'td');
        const props = wordChild(source, 'tcPr');
        const fill = wordColor(wordAttribute(wordChild(props, 'shd'), 'fill'));
        if (fill) cell.style.backgroundColor = fill;
        const width = wordChild(props, 'tcW');
        if (wordAttribute(width, 'type') === 'dxa') cell.style.width = wordLength(wordAttribute(width, 'w'), .05);
        const colSpan = Number(wordValue(props, 'gridSpan'));
        if (colSpan > 1) cell.colSpan = colSpan;
        await blocks(cell, source);
        rendered.append(cell);
      }
      tbody.append(rendered);
    }
    target.append(tbody);
    return target;
  }
  async function blocks(target, source) {
    for (const node of source.children) {
      if (node.localName === 'p') target.append(await paragraph(node));
      if (node.localName === 'tbl') target.append(await table(node));
      if (node.localName === 'sdt') {
        const content = wordChild(node, 'sdtContent');
        if (content) await blocks(target, content);
      }
    }
  }
  const section = wordChild(body, 'sectPr');
  const pageSize = wordChild(section, 'pgSz'), margins = wordChild(section, 'pgMar');
  const pageWidth = wordLength(wordAttribute(pageSize, 'w'), .05);
  const words = [];
  function addPage() {
    const page = element('div', undefined, 'word-paper');
    if (pageWidth) page.style.maxWidth = pageWidth;
    for (const side of ['left', 'right', 'top', 'bottom']) {
      const value = Number(wordAttribute(margins, side));
      if (value > 0) page.style.setProperty('padding-' + side, 'min(' + value * .05 + 'pt, 8vw)');
    }
    words.push(page);
    return page;
  }
  let page = addPage();
  for (const node of body.children) {
    if (node.localName === 'p') {
      const properties = wordChild(node, 'pPr');
      if (page.children.length && wordToggle(properties, 'pageBreakBefore')) page = addPage();
      page.append(await paragraph(node));
      const breaks = Array.from(node.getElementsByTagNameNS(wordNamespace, 'br'));
      if (breaks.some(item => wordAttribute(item, 'type') === 'page') || wordChild(properties, 'sectPr')) page = addPage();
    } else if (node.localName === 'tbl') page.append(await table(node));
    else if (node.localName === 'sdt') {
      const content = wordChild(node, 'sdtContent');
      if (content) await blocks(page, content);
    }
  }
  if (words.length > 1 && !words.at(-1).children.length) words.pop();
  return { pages: words.map(item => wordTextIndex(item).text), words, pdf: null };
}

function paintWord(view, word, matches, active) {
  const page = word.cloneNode(true);
  const { runs } = wordTextIndex(page);
  let selected = null, first = 0;
  const changes = new Map();
  for (const [index, match] of matches.entries()) {
    if (match.page !== estado.page) continue;
    while (first < runs.length && runs[first].end <= match.start) first++;
    for (let i = first; i < runs.length && runs[i].start < match.end; i++) {
      const { start, end, node } = runs[i];
      if (start === end) continue;
      if (!changes.has(node)) changes.set(node, []);
      changes.get(node).push({ start: Math.max(match.start, start) - start, end: Math.min(match.end, end) - start, active: index === active });
    }
  }
  for (const [node, positions] of changes) {
    const replacement = document.createDocumentFragment();
    let offset = 0;
    for (const position of positions) {
      replacement.append(document.createTextNode(node.data.slice(offset, position.start)));
      const mark = element('mark', node.data.slice(position.start, position.end), position.active ? 'active' : '');
      replacement.append(mark);
      if (position.active && !selected) selected = mark;
      offset = position.end;
    }
    replacement.append(document.createTextNode(node.data.slice(offset)));
    node.replaceWith(replacement);
  }
  view.replaceChildren(page);
  view.scrollTop = 0;
  if (selected) view.scrollTop = Math.max(0, selected.getBoundingClientRect().top - view.getBoundingClientRect().top - 28);
}

// ───────────── Búsqueda ─────────────
function searchable(text) {
  let folded = '', offset = 0;
  const positions = [];
  for (const char of text) {
    const value = normalize(char).replace(/\s/g, ' ');
    if ((!value || (value === ' ' && folded.endsWith(' '))) && positions.length) {
      positions.at(-1).end = offset + char.length;
    } else {
      folded += value;
      for (let n = 0; n < value.length; n++) positions.push({ start: offset, end: offset + char.length });
    }
    offset += char.length;
  }
  return { folded, positions };
}
function findMatches(pages, query) {
  const term = searchable(query.trim()).folded;
  if (!term) return [];
  const matches = [];
  pages.forEach((text, page) => {
    const { folded, positions } = searchable(text);
    for (let index = folded.indexOf(term); index !== -1; index = folded.indexOf(term, index + term.length)) {
      matches.push({ page, start: positions[index].start, end: positions[index + term.length - 1].end });
    }
  });
  return matches;
}

// ───────────── PDF ─────────────
async function renderPdfPage(pdf, page, view, width, revision) {
  const source = await pdf.getPage(page + 1);
  const viewport = source.getViewport({ scale: Math.min(1.65, width / source.getViewport({ scale: 1 }).width) });
  const pixelRatio = Math.min(window.devicePixelRatio || 1, 2);
  const canvas = element('canvas');
  canvas.width = Math.ceil(viewport.width * pixelRatio);
  canvas.height = Math.ceil(viewport.height * pixelRatio);
  canvas.setAttribute('aria-label', 'Página ' + (page + 1));
  const paper = element('div', undefined, 'pdf-paper');
  paper.style.width = viewport.width + 'px';
  paper.style.height = viewport.height + 'px';
  paper.style.setProperty('--total-scale-factor', viewport.scale * viewport.userUnit);
  const overlay = element('div', undefined, 'pdf-matches');
  overlay.setAttribute('aria-hidden', 'true');
  const textLayer = element('div', undefined, 'pdf-text-layer');
  paper.append(canvas, overlay, textLayer);
  if (revision !== paintRevision) return null;
  const data = await source.getTextContent();
  if (revision !== paintRevision) return null;
  const { runs } = pdfTextRuns(data.items);
  const { TextLayer } = await pdfLibrary();
  if (revision !== paintRevision) return null;
  const layer = new TextLayer({ textContentSource: data, container: textLayer, viewport });
  const render = source.render({ canvas, canvasContext: canvas.getContext('2d'), viewport, transform: [pixelRatio, 0, 0, pixelRatio, 0, 0] });
  const [canvasResult, textResult] = await Promise.allSettled([render.promise, layer.render()]);
  if (canvasResult.status === 'rejected') throw canvasResult.reason;
  if (revision !== paintRevision) return null;
  view.replaceChildren(paper);
  return { pdf, page, width, paper, overlay, runs, spans: textResult.status === 'fulfilled' ? layer.textDivs : [] };
}
function highlightPdf(pageView, matches, active) {
  const { page, paper, overlay, runs, spans } = pageView;
  overlay.replaceChildren();
  if (!spans.length) return null;
  const paperRect = paper.getBoundingClientRect();
  let firstRun = 0, selected = null;
  for (const [index, match] of matches.entries()) {
    if (match.page !== page) continue;
    while (firstRun < runs.length && runs[firstRun].end <= match.start) firstRun++;
    for (let run = firstRun; run < spans.length && runs[run].start < match.end; run++) {
      const { start, end } = runs[run];
      const text = spans[run].firstChild;
      if (text?.nodeType !== 3 || start === end) continue;
      const range = document.createRange();
      range.setStart(text, Math.max(0, match.start - start));
      range.setEnd(text, Math.min(end, match.end) - start);
      for (const rect of range.getClientRects()) {
        if (!rect.width || !rect.height) continue;
        const marker = element('span', undefined, index === active ? 'selected' : '');
        marker.style.left = (rect.left - paperRect.left) + 'px';
        marker.style.top = (rect.top - paperRect.top) + 'px';
        marker.style.width = rect.width + 'px';
        marker.style.height = rect.height + 'px';
        overlay.append(marker);
        if (index === active && !selected) selected = marker;
      }
    }
  }
  return selected;
}

// ───────────── Estado para Blazor ─────────────
function resumen(extra) {
  const { page, pdf, pages, matches, active, query } = estado;
  const unidad = pdf ? 'Página' : 'Sección';
  let info = '';
  if (query) {
    info = matches.length
      ? (active >= 0 ? (active + 1) + ' de ' : '') + matches.length + ' ' + (matches.length === 1 ? 'coincidencia' : 'coincidencias')
      : (pages.some(p => p.trim()) ? 'Sin coincidencias' : 'El documento no tiene texto para buscar');
  }
  return {
    pagina: page + 1, total: pages.length, unidad,
    paginador: !(!pdf && Boolean(estado.words) && pages.length === 1),
    coincidencias: matches.length, info: info + (extra || ''), conTexto: pages.some(p => p.trim())
  };
}

async function paint() {
  const view = estado.vista;
  if (!view || !estado.url) return resumen();
  const revision = ++paintRevision;
  const { page, pdf, pages, matches, active } = estado;
  const text = pages[page] ?? '';
  if (pdf) {
    const width = Math.max(100, view.clientWidth - 26);
    try {
      const cached = displayedPdfPage;
      if (cached?.pdf !== pdf || cached.page !== page || cached.width !== width) {
        view.replaceChildren(element('p', 'Cargando página…', 'hint'));
        const rendered = await renderPdfPage(pdf, page, view, width, revision);
        if (revision !== paintRevision || !rendered) return resumen();
        displayedPdfPage = rendered;
        view.scrollTop = 0;
      } else if (view.firstElementChild !== cached.paper) {
        view.replaceChildren(cached.paper);
      }
      const selected = highlightPdf(displayedPdfPage, matches, active);
      if (selected) {
        const offset = selected.getBoundingClientRect().top - view.getBoundingClientRect().top;
        view.scrollTop = Math.max(0, view.scrollTop + offset - view.clientHeight * .34);
      } else if (matches.some(match => match.page === page) && !displayedPdfPage.spans.length) {
        return resumen(' · Sin resaltado en esta página');
      }
      return resumen();
    } catch {
      if (revision !== paintRevision) return resumen();
      displayedPdfPage = null;
      if (!text.trim()) {
        view.replaceChildren(element('p', 'No se pudo mostrar esta página.', 'error'));
        return resumen();
      }
      paintText(view, text, matches, active);
      return { ...resumen(), info: 'Vista de texto disponible para esta página' };
    }
  }
  if (estado.words) {
    paintWord(view, estado.words[page], matches, active);
    return resumen();
  }
  paintText(view, text, matches, active);
  return resumen();
}

function paintText(view, text, matches, active) {
  const pre = element('pre');
  let offset = 0, selected;
  matches.forEach((match, index) => {
    if (match.page !== estado.page) return;
    pre.append(document.createTextNode(text.slice(offset, match.start)));
    const mark = element('mark', text.slice(match.start, match.end), index === active ? 'active' : '');
    pre.append(mark);
    if (index === active) selected = mark;
    offset = match.end;
  });
  pre.append(document.createTextNode(text.slice(offset) || (!text ? 'El archivo no contiene texto.' : '')));
  view.replaceChildren(pre);
  view.scrollTop = 0;
  if (selected) view.scrollTop = Math.max(0, selected.getBoundingClientRect().top - view.getBoundingClientRect().top - 24);
}

function goToMatch(delta) {
  const total = estado.matches.length;
  if (!total) return;
  const next = estado.active + delta;
  estado.active = estado.active < 0 ? (delta > 0 ? 0 : total - 1) : (next + total) % total;
  estado.page = estado.matches[estado.active].page;
}

// ───────────── API para Blazor (JS interop) ─────────────

/** Carga (o reutiliza) el documento de la URL y lo pinta en la vista. */
export async function abrir(vista, url, nombre, extension) {
  estado.vista = vista;
  if (!resizeHook) {
    resizeHook = true;
    window.addEventListener('resize', () => { if (estado.vista?.isConnected) paint(); });
  }
  if (estado.url !== url) {
    const respuesta = await fetch(url, { credentials: 'same-origin', cache: 'no-store' });
    if (!respuesta.ok) throw new Error('No se pudo obtener el documento.');
    const leido = await readDocument(await respuesta.arrayBuffer(), (extension || '').toLowerCase());
    estado.pdf?.destroy().catch(() => {});
    displayedPdfPage = null;
    Object.assign(estado, { words: null }, leido, { url, nombre, page: 0 });
  }
  Object.assign(estado, { query: '', matches: [], active: -1 });
  return paint();
}

export function buscar(consulta) {
  const query = (consulta || '').trim();
  if (query === estado.query && estado.matches.length) goToMatch(1);
  else {
    estado.query = query;
    estado.matches = findMatches(estado.pages, query);
    estado.active = -1;
    if (estado.matches.length) goToMatch(1);
  }
  return paint();
}

export function coincidencia(delta) { goToMatch(delta); return paint(); }

export function irPagina(numero) {
  const index = Number.isInteger(numero) ? numero - 1 : estado.page;
  estado.page = Math.max(0, Math.min(estado.pages.length - 1, index));
  estado.active = estado.matches.findIndex(match => match.page === estado.page);
  return paint();
}

export function cerrar() { paintRevision++; estado.vista = null; }

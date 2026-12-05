// Utilidades mínimas de interfaz (sin lógica de evaluación).
// kemEnfocar: mueve el foco al encabezado de la etapa, como navigate(step, focus) de L_M1/AR_M1.
window.kemEnfocar = (id) => {
  const nodo = document.getElementById(id);
  if (!nodo) return;
  window.scrollTo(0, 0);
  nodo.focus({ preventScroll: true });
};

// kemMarcado: marca un rectángulo [izq, arriba, ancho, alto] en % sobre una captura (arrastre de «Ubicación en la
// captura» de L_M2/M7). Solo devuelve coordenadas; la validación (validateBox) la hace el Dominio.
window.kemMarcado = {
  // conservar = true: no descarta zonas pequeñas (M7 las valida en el Dominio y avisa «Marca una zona más amplia.»).
  iniciar(id, caja, conservar) {
    const zona = document.getElementById(id);
    if (!zona) return;
    const marca = zona.querySelector('.kem-marca') || zona.appendChild(Object.assign(document.createElement('div'), { className: 'kem-marca' }));
    const pintar = (c) => {
      zona.dataset.caja = c ? JSON.stringify(c) : '';
      marca.hidden = !c;
      if (c) Object.assign(marca.style, { left: c[0] + '%', top: c[1] + '%', width: c[2] + '%', height: c[3] + '%' });
    };
    pintar(Array.isArray(caja) && caja.length === 4 ? caja : null);
    if (zona.dataset.kemMarcado) return;
    zona.dataset.kemMarcado = '1';
    let inicio = null;
    const punto = (e) => {
      const r = zona.getBoundingClientRect();
      return [Math.min(100, Math.max(0, (e.clientX - r.left) / r.width * 100)), Math.min(100, Math.max(0, (e.clientY - r.top) / r.height * 100))];
    };
    const caja2 = (a, b) => [Math.min(a[0], b[0]), Math.min(a[1], b[1]), Math.abs(a[0] - b[0]), Math.abs(a[1] - b[1])].map(n => Math.round(n * 1000) / 1000);
    zona.addEventListener('pointerdown', (e) => { e.preventDefault(); inicio = punto(e); zona.setPointerCapture(e.pointerId); pintar(caja2(inicio, inicio)); });
    zona.addEventListener('pointermove', (e) => { if (inicio) pintar(caja2(inicio, punto(e))); });
    zona.addEventListener('pointerup', (e) => {
      if (!inicio) return;
      const c = caja2(inicio, punto(e));
      inicio = null;
      pintar(conservar || (c[2] > 0.3 && c[3] > 0.3) ? c : null); // mínimo 0.3 % como el prototipo L_M2
    });
  },
  leer(id) {
    const zona = document.getElementById(id);
    return zona && zona.dataset.caja ? JSON.parse(zona.dataset.caja) : null;
  },
  limpiar(id) {
    const zona = document.getElementById(id);
    if (!zona) return;
    zona.dataset.caja = '';
    const marca = zona.querySelector('.kem-marca');
    if (marca) marca.hidden = true;
  }
};

// kemPegado: al pegar (Ctrl+V) una imagen en la zona, la entrega al InputFile indicado (como «Pega una captura» de
// L_M2/M6). La imagen no sale del navegador salvo hacia la API de KEM.
window.kemPegado = (zonaId, inputId, estadoId) => {
  const zona = document.getElementById(zonaId);
  if (!zona || zona.dataset.kemPegado) return;
  zona.dataset.kemPegado = '1';
  zona.addEventListener('paste', (e) => {
    const input = document.getElementById(inputId);
    const estado = estadoId ? document.getElementById(estadoId) : null;
    const archivo = [...(e.clipboardData?.items || [])].find(i => i.kind === 'file' && /^image\/(png|jpeg|webp)$/.test(i.type))?.getAsFile();
    e.preventDefault();
    if (!archivo || !input) { if (estado) estado.textContent = 'Copia una imagen al portapapeles y vuelve a pegarla.'; return; }
    if (estado) estado.textContent = '';
    const dt = new DataTransfer();
    dt.items.add(new File([archivo], archivo.name || 'captura-pegada.png', { type: archivo.type }));
    input.files = dt.files;
    input.dispatchEvent(new Event('change', { bubbles: true }));
  });
};

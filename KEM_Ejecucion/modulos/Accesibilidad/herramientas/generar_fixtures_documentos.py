"""
Genera los fixtures SINTÉTICOS de la vía automática del paso 2 (sin dependencias externas):
  tests/fixtures/manual_sintetico.docx  (párrafos + una tabla)
  tests/fixtures/srs_sintetico.pdf      (dos páginas, Helvetica con WinAnsiEncoding)

    python -I herramientas/generar_fixtures_documentos.py tests/fixtures
Los textos describen sistemas ficticios; no corresponden a ningún sistema real.
"""
import os
import sys
import zipfile
from xml.sax.saxutils import escape

FECHA_FIJA = (2026, 1, 1, 0, 0, 0)  # zip determinista

W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"

PARRAFOS_ANTES = [
    "Manual de usuario sintético: Biblioteca Sintética",
    "Documento de prueba con datos ficticios. No describe ningún sistema real.",
    "1. Funciones del sistema",
]
TABLA = [
    ["Función", "Descripción", "Actor"],
    ["Iniciar sesión", "Ingreso con usuario y contraseña.", "Lector registrado"],
    ["Buscar libro", "Búsqueda por título o autor.", "Lector"],
    ["Reservar ejemplar", "Reserva de un ejemplar disponible.", "Lector registrado"],
]
PARRAFOS_DESPUES = [
    "2. Idiomas",
    "La interfaz debe estar disponible en español e inglés.",
    "3. Reglas de negocio",
    "Un lector puede reservar como máximo tres ejemplares a la vez.",
]


def parrafo(texto):
    return f'<w:p><w:r><w:t xml:space="preserve">{escape(texto)}</w:t></w:r></w:p>'


def tabla(filas):
    xml = ['<w:tbl><w:tblPr><w:tblW w:w="0" w:type="auto"/></w:tblPr>']
    for fila in filas:
        xml.append("<w:tr>" + "".join(f"<w:tc>{parrafo(c)}</w:tc>" for c in fila) + "</w:tr>")
    xml.append("</w:tbl>")
    return "".join(xml)


def generar_docx(ruta):
    cuerpo = "".join(map(parrafo, PARRAFOS_ANTES)) + tabla(TABLA) + "".join(map(parrafo, PARRAFOS_DESPUES))
    documento = (f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                 f'<w:document xmlns:w="{W}"><w:body>{cuerpo}<w:sectPr/></w:body></w:document>')
    tipos = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
             '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
             '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
             '<Default Extension="xml" ContentType="application/xml"/>'
             '<Override PartName="/word/document.xml" '
             'ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>'
             '</Types>')
    rels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" '
            'Target="word/document.xml"/></Relationships>')
    with zipfile.ZipFile(ruta, "w", zipfile.ZIP_DEFLATED) as z:
        for nombre, contenido in (("[Content_Types].xml", tipos), ("_rels/.rels", rels), ("word/document.xml", documento)):
            info = zipfile.ZipInfo(nombre, FECHA_FIJA)
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, contenido.encode("utf-8"))


PAGINAS_PDF = [
    ["SRS sintético: Sistema de Turnos Sintético",
     "Especificación de requisitos con datos ficticios.",
     "RF-01: El usuario puede solicitar un turno.",
     "RF-02: El usuario puede cancelar un turno."],
    ["Idiomas: la interfaz debe estar en español.",
     "Regla: un usuario no puede tener más de dos turnos activos."],
]


def texto_pdf(s):
    b = s.encode("cp1252")  # WinAnsiEncoding
    return b.replace(b"\\", b"\\\\").replace(b"(", b"\\(").replace(b")", b"\\)")


def generar_pdf(ruta):
    objetos = {}
    objetos[1] = b"<< /Type /Catalog /Pages 2 0 R >>"
    kids, siguiente = [], 3
    fuente = 3 + 2 * len(PAGINAS_PDF)
    for lineas in PAGINAS_PDF:
        pagina, contenido = siguiente, siguiente + 1
        siguiente += 2
        kids.append(f"{pagina} 0 R")
        flujo = b"BT /F1 12 Tf 72 770 Td 16 TL\n" + b"".join(b"(" + texto_pdf(l) + b") Tj T*\n" for l in lineas) + b"ET"
        objetos[contenido] = b"<< /Length " + str(len(flujo)).encode() + b" >>\nstream\n" + flujo + b"\nendstream"
        objetos[pagina] = (f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] "
                           f"/Resources << /Font << /F1 {fuente} 0 R >> >> /Contents {contenido} 0 R >>").encode()
    objetos[2] = f"<< /Type /Pages /Kids [{' '.join(kids)}] /Count {len(kids)} >>".encode()
    objetos[fuente] = b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"

    salida = bytearray(b"%PDF-1.4\n%\xe2\xe3\xcf\xd3\n")
    desplazamientos = {}
    for n in sorted(objetos):
        desplazamientos[n] = len(salida)
        salida += f"{n} 0 obj\n".encode() + objetos[n] + b"\nendobj\n"
    xref = len(salida)
    total = max(objetos) + 1
    salida += f"xref\n0 {total}\n0000000000 65535 f \n".encode()
    for n in range(1, total):
        salida += f"{desplazamientos[n]:010d} 00000 n \n".encode()
    salida += f"trailer\n<< /Size {total} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode()
    with open(ruta, "wb") as f:
        f.write(salida)


if __name__ == "__main__":
    carpeta = sys.argv[1] if len(sys.argv) > 1 else "tests/fixtures"
    generar_docx(os.path.join(carpeta, "manual_sintetico.docx"))
    generar_pdf(os.path.join(carpeta, "srs_sintetico.pdf"))
    print("Fixtures generados en", carpeta)

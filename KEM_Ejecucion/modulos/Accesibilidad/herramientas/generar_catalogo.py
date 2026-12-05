"""
Genera Datos/criterios_catalogo.json a partir del libro de criterios de la prueba piloto.

Uso:
    python -I herramientas/generar_catalogo.py "<ruta al .xlsx>" Datos/criterios_catalogo.json

Fuente usada para el catálogo actual: WCAG_2.2_criterios_por_discapacidad_VERSION_02.xlsx

Reglas de transformación (documentadas en el README, sección "Catálogo"):
  * Cada hoja del libro corresponde a un perfil. La unión de las hojas da los perfiles de cada criterio
    (asignación "de trabajo", pendiente P5).
  * Un criterio aparece una sola vez (D2). Si la pregunta difiere entre hojas, se toma la de la primera
    hoja en el orden Visual, Física, Auditiva-habla, Cognitiva.
  * Las notas del piloto escritas después del signo "?" (p. ej. "(CAMBIO)", "COMO LO VERIFICO?")
    se quitan de la pregunta y se listan en la salida estándar para revisión.
  * Las columnas se localizan por su encabezado ("Pregunta", "Cómo verificar", "Recomendación"),
    así el script sirve para la versión 1 (sin "Cómo verificarlo") y la versión 2 del libro.
  * Las hojas que no son de un perfil (Tiempos, Cambios, Inconsistencias) se omiten.
Requiere openpyxl.
"""
import json
import re
import sys

import openpyxl

HOJA_A_PERFIL = [
    ("visual", "Visual"),
    ("sica", "Fisica"),          # "Física por nivel"
    ("auditiva", "AuditivaHabla"),
    ("cognitiva", "Cognitiva"),
]
PATRON_ID = re.compile(r"^\d+\.\d+\.\d+$")


def perfil_de_hoja(titulo: str) -> str | None:
    t = titulo.lower()
    for clave, perfil in HOJA_A_PERFIL:
        if clave in t:
            return perfil
    return None


def columnas(encabezado: tuple) -> dict[str, int | None]:
    def buscar(fragmento: str) -> int | None:
        for i, v in enumerate(encabezado):
            if v and fragmento in str(v).lower():
                return i
        return None
    return {"pregunta": buscar("pregunta"), "verificar": buscar("verificar"), "recomendacion": buscar("recomendaci")}


def celda(fila: tuple, i: int | None) -> str:
    if i is None or i >= len(fila) or fila[i] is None:
        return ""
    return " ".join(str(fila[i]).split())


def limpiar_pregunta(texto: str) -> tuple[str, str]:
    """Devuelve (pregunta, nota_del_piloto)."""
    texto = " ".join(str(texto or "").split())
    i = texto.find("?")
    if i == -1:
        return texto, ""
    return texto[: i + 1], texto[i + 1 :].strip()


def main(ruta_xlsx: str, ruta_salida: str) -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    libro = openpyxl.load_workbook(ruta_xlsx, data_only=True)
    criterios: dict[str, dict] = {}
    notas: list[str] = []
    for hoja in libro:
        perfil = perfil_de_hoja(hoja.title)
        if perfil is None:
            continue
        col = None
        for fila in hoja.iter_rows(values_only=True):
            cid = str(fila[0]).strip() if fila[0] is not None else ""
            if cid.lower().startswith("n.") and "criterio" in cid.lower():
                col = columnas(fila)
                continue
            if not PATRON_ID.match(cid):
                continue
            if col is None or col["pregunta"] is None:
                raise ValueError(f"Hoja {hoja.title}: no se encontró el encabezado con la columna Pregunta")
            pregunta, nota = limpiar_pregunta(celda(fila, col["pregunta"]))
            if nota:
                notas.append(f"{cid} [{perfil}]: {nota}")
            c = criterios.setdefault(cid, {
                "id": cid,
                "nombre_es": str(fila[1]).strip(),
                "nombre_en": str(fila[2]).strip(),
                "nivel": str(fila[3]).strip(),
                "perfiles": [],
                "pregunta": pregunta,
                "como_verificar": celda(fila, col["verificar"]),
                "recomendacion": celda(fila, col["recomendacion"]),
            })
            if c["pregunta"] != pregunta:
                notas.append(f"{cid} [{perfil}]: pregunta distinta a la de la primera hoja; se conserva la primera")
            if perfil not in c["perfiles"]:
                c["perfiles"].append(perfil)

    orden = sorted(criterios.values(), key=lambda c: tuple(int(x) for x in c["id"].split(".")))
    with open(ruta_salida, "w", encoding="utf-8") as f:
        json.dump(orden, f, ensure_ascii=False, indent=2)
        f.write("\n")

    por_nivel = {n: sum(1 for c in orden if c["nivel"] == n) for n in ("A", "AA", "AAA")}
    print(f"Criterios: {len(orden)} {por_nivel}")
    print("Notas del piloto retiradas de las preguntas:")
    for n in notas:
        print("  -", n)


if __name__ == "__main__":
    if len(sys.argv) != 3:
        print(__doc__)
        sys.exit(1)
    main(sys.argv[1], sys.argv[2])

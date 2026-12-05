#!/bin/sh
# Respaldo diario de las 3 bases de KEM (formato custom, se restaura con pg_restore).
# Uno al arrancar y luego todos los días a las 03:30 hora de Lima (08:30 UTC).
set -eu
KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"
TARGET_UTC_SECONDS=30600

backup() {
  stamp=$(date -u +%Y%m%d_%H%M%S)
  for db in kem_ejecucion accesibilidad proteccion_errores; do
    file="/backups/${db}_${stamp}.dump"
    if pg_dump -Fc -d "$db" -f "$file.partial"; then
      mv "$file.partial" "$file"; echo "Respaldo OK: $file"
    else
      rm -f "$file.partial"; echo "ERROR: falló el respaldo de $db" >&2
    fi
  done
  find /backups -name '*.dump' -mtime +"$KEEP_DAYS" -delete
}

mkdir -p /backups
backup
while true; do
  now=$(( $(date +%s) % 86400 ))
  wait=$(( (TARGET_UTC_SECONDS - now + 86400) % 86400 ))
  [ "$wait" -eq 0 ] && wait=86400
  sleep "$wait"
  backup
done

$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot 'imagenes'
New-Item -ItemType Directory -Force $dir | Out-Null
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/10/Screenshot_51.jpg' -OutFile (Join-Path $dir 'venta-menu.jpg')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/10/Screenshot_55.jpg' -OutFile (Join-Path $dir 'venta-fila.jpg')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/10/Screenshot_72.jpg' -OutFile (Join-Path $dir 'factura.jpg')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/10/Screenshot_73.jpg' -OutFile (Join-Path $dir 'credito.jpg')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/06/guardarr.png' -OutFile (Join-Path $dir 'venta-guardar.png')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/07/Screenshot_87.png' -OutFile (Join-Path $dir 'compra-menu.png')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/07/valor_unitario.png' -OutFile (Join-Path $dir 'compra-fila.png')
Invoke-WebRequest -Uri 'https://soportesiges.tsolperu.com/wp-content/uploads/2022/07/GUARDAR_COMPRA.png' -OutFile (Join-Path $dir 'compra-guardar.png')

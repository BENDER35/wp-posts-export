# Guía de Windows · WP Posts Export (.NET)

**Español** · [English](WINDOWS.en.md) · [Asturianu](WINDOWS.ast.md)

Esta guía explica cómo usar la **versión nativa para Windows** de WP Posts
Export. Es un ejecutable autocontenido: **no necesita Python, .NET, LibreOffice
ni ningún otro programa instalado**.

> También existe la versión Python, multiplataforma, documentada en la
> [guía didáctica](GUIA_DIDACTICA.es.md).

---

## 1. Descargar

1. Abre la página de releases:
   <https://github.com/BENDER35/wp-posts-export/releases>
2. Descarga `wp-posts-export-v1.1.0-win-x64.zip`.
3. Haz clic derecho sobre el ZIP y elige **Extraer todo**.
4. Extrae el contenido en una carpeta, por ejemplo
   `C:\Users\tu_usuario\wp-posts-export`.

Dentro verás `WpPostsExport.exe` y varias DLL y carpetas de apoyo. **No muevas
el `.exe` fuera de su carpeta**: necesita los archivos que lo acompañan.

> La versión publicada es para **Windows de 64 bits** (Windows 10 u 11).

## 2. Abrir una terminal en la carpeta

En el Explorador de archivos, abre la carpeta extraída, haz clic en la barra de
direcciones, escribe `powershell` y pulsa Enter. También puedes usar:

```powershell
cd "C:\Users\tu_usuario\wp-posts-export"
```

Comprueba que el ejecutable responde:

```powershell
.\WpPostsExport.exe --version
```

Debe mostrar `WpPostsExport 1.1.0`.

Si Windows SmartScreen muestra un aviso, elige **Más información** →
**Ejecutar de todas formas**. El ejecutable no está firmado digitalmente.

## 3. Primera exportación

```powershell
# WordPress.com gratuito o de pago
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export

# Blog autoalojado
.\WpPostsExport.exe --site https://wordpress.org/news --output export
```

Los archivos aparecen en la carpeta `export`: un PDF y un DOCX por entrada.
La primera vez puede tardar unos segundos: el programa detecta el tipo de blog,
recorre todas las páginas y descarga las imágenes.

Para probar rápido sin descargar todo:

```powershell
.\WpPostsExport.exe --site https://wordpress.org/news --limit 3 --manifest
```

## 4. Ejemplos útiles

```powershell
# Solo PDF
.\WpPostsExport.exe -s https://mi-blog.com -f pdf -o salida

# Solo DOCX, entradas de 2025
.\WpPostsExport.exe -s https://mi-blog.com -f docx `
    --after 2025-01-01T00:00:00 --before 2026-01-01T00:00:00

# Probar 5 entradas y guardar el índice manifest.tsv
.\WpPostsExport.exe -s https://mi-blog.com --limit 5 --manifest

# Cambiar la pausa entre páginas (segundos)
.\WpPostsExport.exe -s https://mi-blog.com --delay 0.5
```

En PowerShell, el carácter de continuación de línea es el acento grave
`` ` ``. También puedes escribir todo el comando en una sola línea.

## 5. Opciones principales

`.\WpPostsExport.exe --help` muestra todas las opciones.

| Opción | Descripción |
|---|---|
| `--site`, `-s` | URL del blog (obligatoria) |
| `--source` | `auto` (por defecto), `wordpress_com` o `self_hosted` |
| `--formats`, `-f` | `pdf`, `docx` o ambos (por defecto ambos) |
| `--output`, `-o` | Carpeta de salida (por defecto `export`) |
| `--limit` | Número máximo de entradas (0 = todas) |
| `--after` / `--before` | Filtro de fechas ISO 8601 |
| `--status` | `publish`, `draft`, `private`… (requiere autenticación) |
| `--per-page` | Entradas por petición (máx. 100) |
| `--manifest` | Genera `manifest.tsv` con el índice |
| `--token` | Token OAuth/Bearer |
| `--username` | Usuario para autenticación básica autoalojada |
| `--password-env` | Variable de entorno con la contraseña de aplicación |
| `--font` | Fuente TTF para Unicode en PDF |
| `--font-cjk`, `--font-cyrillic`, `--font-arabic` | Fuentes para escrituras específicas |
| `--delay` | Pausa entre páginas (por defecto 0,2 s) |
| `--timeout` | Tiempo máximo por petición (por defecto 30 s) |
| `--verbose`, `-v` | Registro detallado |
| `--version` | Muestra la versión |
| `--help`, `-h` | Muestra la ayuda |

## 6. Blogs privados y borradores

### 6.1. Autoalojado: contraseña de aplicación

En WordPress, entra en **Usuarios → Perfil → Contraseñas de aplicación**, crea
una y guárdala. Después, en PowerShell:

```powershell
$env:WP_APP_PASSWORD = "abcd efgh ijkl mnop"
.\WpPostsExport.exe -s https://mi-blog.com -u mi_usuario `
    --status draft,publish -o privado
```

La contraseña se lee de la variable de entorno y no queda en el historial de
comandos. Si prefieres pasarla directamente, existe `--password`, pero se
recomienda evitar esa opción.

### 6.2. WordPress.com: token OAuth

```powershell
$env:WP_TOKEN = "tu_token"
.\WpPostsExport.exe -s https://miblog.wordpress.com --token $env:WP_TOKEN `
    --status draft -o borradores
```

Sin autenticación solo se exporta el contenido público. Las entradas protegidas
por contraseña y los comentarios no forman parte de la exportación.

## 7. Fuentes y caracteres especiales

El PDF incluye una fuente Unicode integrada (Lato) que cubre español, inglés y
la mayoría de lenguas con alfabeto latino. Para otros alfabetos, indica una
fuente TTF de Windows:

```powershell
# Cirílico
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-cyrillic "C:\Windows\Fonts\segoeui.ttf"

# Chino, japonés o coreano
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-cjk "C:\Windows\Fonts\msyh.ttc"

# Árabe
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-arabic "C:\Windows\Fonts\segoeui.ttf"
```

Puedes usar `--font` para cambiar la fuente principal. El DOCX usa las fuentes
habituales de Word y no necesita esta configuración.

## 8. Dónde quedan los archivos

- Un `.pdf` y/o `.docx` por entrada.
- `manifest.tsv` si usas `--manifest` (se abre con Excel o el Bloc de notas).
- Los nombres incluyen el ID y el título: `123-Mi_entrada.pdf`.
- Si vuelves a exportar, los archivos con el mismo nombre se sobrescriben.

## 9. Compilar desde el código fuente

Solo necesitas esto si quieres modificar el programa. La versión publicada ya
viene compilada.

Requisitos: [.NET SDK 10](https://dotnet.microsoft.com/download) y Git.

```powershell
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export\dotnet

# Compilar
dotnet build WpPostsExport\WpPostsExport.csproj -c Release

# Ejecutar las pruebas
dotnet test WpPostsExport.Tests\WpPostsExport.Tests.csproj -c Release

# Generar una carpeta autocontenida para Windows x64
dotnet publish WpPostsExport\WpPostsExport.csproj -c Release `
    -r win-x64 --self-contained true -p:PublishSingleFile=false `
    -p:DebugType=None -p:DebugSymbols=false -o publish\win-x64
```

El resultado queda en `dotnet\publish\win-x64`. Esa carpeta es la que se
comprime en el ZIP de release.

## 10. Solución de problemas

**«No se encuentra WpPostsExport.exe»**
Asegúrate de estar en la carpeta correcta y escribe `.\WpPostsExport.exe`.

**SmartScreen o el antivirus bloquean el ejecutable**
Es habitual en ejecutables nuevos sin firma. Verifica que lo descargaste de la
página oficial de releases y elige ejecutar de todas formas.

**Error 401 o 403**
El blog requiere autenticación. Usa `--token` o `--username` con
`--password-env`. Comprueba que la contraseña de aplicación sea válida.

**Error 404 o «no se pudo detectar una API WordPress»**
Comprueba la URL. Si el blog está en una subcarpeta, inclúyela:
`https://ejemplo.com/blog`. Como último recurso, fuerza `--source`.

**El PDF muestra caracteres vacíos o cuadros**
Indica una fuente TTF que contenga esos caracteres con `--font`,
`--font-cjk`, `--font-cyrillic` o `--font-arabic`.

**Se detiene en una entrada**
El programa continúa con las demás y muestra un resumen de errores. Prueba a
subir `--timeout` o bajar `--per-page`.

**WordPress.com limita las peticiones**
Aumenta `--delay` (por ejemplo, `--delay 1`) y vuelve a intentarlo.

## 11. Diferencias con la versión Python

| | Windows (.NET) | Python |
|---|---|---|
| Instalación | Descomprimir el ZIP | Python + dependencias |
| Formatos | PDF y DOCX | PDF y DOCX |
| PDF | QuestPDF/Skia | ReportLab |
| DOCX | Open XML SDK | python-docx |
| Autocontenido | Sí | No |
| Mismas opciones | Sí | Sí |

Las dos versiones usan la misma API REST, los mismos filtros y producen
documentos equivalentes. La versión .NET es la recomendada en Windows si no
quieres instalar Python.

## 12. Verificación

La versión Windows se compila y prueba automáticamente en cada cambio. Las
pruebas cubren detección de API, paginación, limpieza de HTML, generación real
de PDF y DOCX con imágenes, y el manifiesto. También se ha probado la
exportación completa contra `en.blog.wordpress.com` y `wordpress.org/news`.

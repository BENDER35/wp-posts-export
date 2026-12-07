# WP Posts Export · PDF & DOCX

[![Pruebas](https://github.com/BENDER35/wp-posts-export/actions/workflows/tests.yml/badge.svg)](https://github.com/BENDER35/wp-posts-export/actions/workflows/tests.yml)
[![Licencia: MIT](https://img.shields.io/badge/licencia-MIT-blue.svg)](LICENSE)

**Español** · [English](README.en.md) · [Asturianu](README.ast.md)

Exporta **todas las entradas** de un blog WordPress a **PDF** y/o **DOCX**.
Funciona con **WordPress.com (plan gratuito o de pago)**, con dominios propios
alojados en WordPress.com y con **instalaciones autoalojadas** (WordPress.org).
No necesita plugins ni acceso al servidor: usa la API REST pública del blog.

Hay dos versiones con las mismas opciones:

- **Windows (.NET 10)**: ejecutable autocontenido, sin instalar Python.
- **Python 3.10+**: multiplataforma (Linux, macOS y Windows).

> Guía paso a paso: **[docs/GUIA_DIDACTICA.es.md](docs/GUIA_DIDACTICA.es.md)**
> Guía de Windows: **[docs/WINDOWS.es.md](docs/WINDOWS.es.md)**

---

## Características

- Detección automática del tipo de blog (WordPress.com o autoalojado).
- Versión Windows autocontenida (.NET) y versión Python multiplataforma.
- Paginación completa: descarga **todas** las entradas, no solo la primera página.
- Filtros por fecha (`--after`, `--before`), estado y límite de entradas.
- Limpieza de HTML: elimina scripts, iframes y estilos; conserva títulos,
  párrafos, listas, citas, tablas, código e **imágenes**.
- Imágenes descargadas e incrustadas en PDF y DOCX.
- PDF con portada de metadatos, pie de página, enlaces y soporte Unicode
  (español, cirílico, etc. con fuentes TTF).
- DOCX con estilos de Word, hipervínculos reales e imágenes.
- `manifest.tsv` opcional con el índice de entradas exportadas.
- Autenticación para blogs privados o borradores (token OAuth o contraseña
  de aplicación).
- Sin dependencias de navegador, Pandoc, LibreOffice ni wkhtmltopdf.

## Inicio rápido

Requisitos: Python 3.10 o superior y Git.

```bash
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export
python3 -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt

# WordPress.com gratuito o de pago
python wp_posts_export.py --site https://en.blog.wordpress.com --output export

# Blog autoalojado
python wp_posts_export.py --site https://wordpress.org/news --output export
```

Los archivos aparecen en `export/`, un PDF y un DOCX por entrada.

## Versión Windows (.NET)

Si no quieres instalar Python, descarga
`wp-posts-export-v1.1.0-win-x64.zip` desde la
[página de releases](https://github.com/BENDER35/wp-posts-export/releases),
descomprímelo y ejecuta:

```powershell
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export
```

Es un ejecutable **autocontenido para Windows de 64 bits**: no necesita .NET,
Python ni programas adicionales. Acepta las mismas opciones que la versión
Python (`--formats`, `--after`, `--limit`, `--token`, `--manifest`, etc.).

La guía completa está en **[docs/WINDOWS.es.md](docs/WINDOWS.es.md)**.

## Ejemplos de uso

```bash
# Solo PDF, todas las entradas
python wp_posts_export.py -s https://mi-blog.com -f pdf -o salida

# Solo DOCX, entradas de 2025
python wp_posts_export.py -s https://mi-blog.com -f docx \
    --after 2025-01-01T00:00:00 --before 2026-01-01T00:00:00

# Probar con 5 entradas y guardar el índice
python wp_posts_export.py -s https://mi-blog.com --limit 5 --manifest

# Blog privado autoalojado (contraseña de aplicación de WordPress)
export WP_APP_PASSWORD='abcd efgh ijkl mnop'
python wp_posts_export.py -s https://mi-blog.com -u mi_usuario \
    --status draft,publish -o privado

# WordPress.com privado o borradores (token OAuth)
python wp_posts_export.py -s https://mi-blog.wordpress.com --token "$WP_TOKEN" \
    --status draft -o borradores

# Fuente Unicode personalizada para PDF
python wp_posts_export.py -s https://mi-blog.com \
    --font /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf
```

Opciones principales (`--help` para todas):

| Opción | Descripción |
|---|---|
| `--site`, `-s` | URL del blog (obligatoria) |
| `--formats`, `-f` | `pdf`, `docx` o ambos (por defecto ambos) |
| `--output`, `-o` | Carpeta de salida (por defecto `export`) |
| `--limit` | Número máximo de entradas (0 = todas) |
| `--after` / `--before` | Filtro de fechas ISO 8601 |
| `--status` | `publish`, `draft`, `private`… (requiere autenticación) |
| `--per-page` | Entradas por petición (máx. 100) |
| `--manifest` | Genera `manifest.tsv` |
| `--token` | Token OAuth/Bearer |
| `--username` / `--password-env` | Autenticación básica autoalojada |
| `--font` | TTF para PDF Unicode |
| `--verbose`, `-v` | Registro detallado |

## Cómo funciona

1. **Detecta** si el sitio es WordPress.com o autoalojado.
2. **Recorre** la API REST por páginas (`/wp/v2/posts`, `number`/`offset` o
   `per_page`/`page`) respetando límites y reintentos.
3. **Normaliza** cada entrada: título, fecha, autor, categorías, etiquetas,
   extracto y contenido HTML.
4. **Limpia** el HTML y descarga las imágenes.
5. **Genera** PDF y DOCX. La versión Python usa ReportLab y python-docx; la
   versión Windows usa QuestPDF y Open XML SDK.

## Estructura del proyecto

- `wp_posts_export.py` y `requirements.txt`: versión Python.
- `dotnet/WpPostsExport`: versión Windows/.NET.
- `dotnet/WpPostsExport.Tests`: pruebas xUnit de la versión .NET.
- `docs/`: guías didácticas y de Windows en español, inglés y asturiano.
- `.github/workflows/` y `.gitlab-ci.yml`: pruebas, releases y espejo.

## Límites y notas

- Solo se exporta lo que la API REST expone públicamente. Sin autenticación no
  se pueden descargar borradores, entradas privadas ni contenido tras paywall.
- Las entradas protegidas por contraseña no se incluyen.
- Los comentarios no forman parte de la exportación.
- WordPress.com puede limitar peticiones; el script reintenta con espera.
- Para idiomas no latinos en PDF, instala una fuente TTF adecuada y pásala con
  `--font` (y `--font-cjk`, `--font-cyrillic` o `--font-arabic` si procede).
- Usa `--delay` si tu servidor limita la tasa de peticiones.

## Pruebas

```bash
# Versión Python
python -m unittest discover -s tests -v

# Versión .NET
dotnet test dotnet/WpPostsExport.Tests/WpPostsExport.Tests.csproj -c Release
```

Las pruebas cubren paginación, limpieza de HTML, listas y generación real de
PDF/DOCX en ambas versiones. También se han validado exportaciones reales contra
`en.blog.wordpress.com` y `wordpress.org/news`.

## Espejo y sincronización

- GitHub (principal): <https://github.com/BENDER35/wp-posts-export>
- GitLab (espejo): <https://gitlab.com/BENDER_5000/wp-posts-export>

La sincronización es **automática y bidireccional** mediante GitHub Actions y
GitLab CI (`.github/workflows/mirror.yml` y `.gitlab-ci.yml`), además de un
script manual `scripts/mirror_sync.sh`. Consulta la guía para configurarlo.

## Registro de cambios

Consulta [CHANGELOG.md](CHANGELOG.md) para ver las novedades de cada versión.

## Licencia

MIT © 2026 BENDER35. Ver [LICENSE](LICENSE).


## Uso en Windows

- **WSL2 (recomendado):** `wsl --install`, después abre Ubuntu y ejecuta los scripts `.sh` como en Linux.
- **PowerShell nativo:** los scripts de espejo tienen versión `.ps1` en `scripts/`:

```powershell
$env:GITLAB_TOKEN = "tu-token-de-gitlab"
.\scripts\mirror-to-gitlab.ps1
$env:GH_TOKEN = "tu-token-de-github"
.\scripts\mirror-to-github.ps1
```

- Si el script principal solo existe en Bash, ejecútalo desde WSL o Git Bash.


## Uso en Android

- **Termux (recomendado):** instala Termux desde F-Droid y ejecuta `pkg update && pkg install git openssh`; después clona el repositorio con `git clone <url>`.
- **Scripts de espejo para Termux:** están en `scripts/` con el sufijo `.termux.sh`:

```bash
export GITLAB_TOKEN="tu-token-de-gitlab"
./scripts/mirror-to-gitlab.termux.sh
export GH_TOKEN="tu-token-de-github"
./scripts/mirror-to-github.termux.sh
```

- Los scripts `.sh` originales también funcionan en Termux. Si alguna herramienta requiere escritorio, usa `proot-distro install ubuntu`.

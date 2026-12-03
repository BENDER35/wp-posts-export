# WP Posts Export · PDF & DOCX

[![Pruebes](https://github.com/BENDER35/wp-posts-export/actions/workflows/tests.yml/badge.svg)](https://github.com/BENDER35/wp-posts-export/actions/workflows/tests.yml)
[![Llicencia: MIT](https://img.shields.io/badge/llicencia-MIT-blue.svg)](LICENSE)

[Español](README.md) · [English](README.en.md) · **Asturianu**

Esporta **toles entraes** d'un blog WordPress a **PDF** y/o **DOCX**.
Funciona con **WordPress.com (plan gratuitu o de pagu)**, con dominios propios
alloxaos en WordPress.com y con **instalaciones autoalloxaes** (WordPress.org).
Nun fai falta nengún plugin nin accesu al servidor: usa la API REST pública
del blog.

> Guía pasu a pasu: **[docs/GUIA_DIDACTICA.ast.md](docs/GUIA_DIDACTICA.ast.md)**

---

## Carauterístiques

- Detección automática del tipu de blog (WordPress.com o autoalloxáu).
- Páxinación completa: descarga **toles** entraes, non solo la primer páxina.
- Filtros por data (`--after`, `--before`), estáu y llímite d'entraes.
- Llimpieza d'HTML: desanicia scripts, iframes y estilos; caltién títulos,
  párrafos, llistes, cites, tables, códigu ya **imáxenes**.
- Imáxenes descargaes ya incrustaes en PDF y DOCX.
- PDF con cabecera de metadatos, pie de páxina, enllaces y sofitu Unicode
  (asturianu, cirílicu, etc. con fontes TTF).
- DOCX con estilos de Word, hiperenllaces reales ya imáxenes.
- `manifest.tsv` opcional col índiz d'entraes esportaes.
- Autenticación pa blogs privaos o borradores (token OAuth o contraseña
  d'aplicación).
- Ensin dependencies de navegador, Pandoc, LibreOffice nin wkhtmltopdf.

## Entamu rápidu

Requisitos: Python 3.10 o superior y Git.

```bash
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export
python3 -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt

# WordPress.com gratuitu o de pagu
python wp_posts_export.py --site https://en.blog.wordpress.com --output export

# Blog autoalloxáu
python wp_posts_export.py --site https://wordpress.org/news --output export
```

Los ficheros apaecen n'`export/`, un PDF y un DOCX por entrada.

## Exemplos d'usu

```bash
# Solo PDF, toles entraes
python wp_posts_export.py -s https://mi-blog.com -f pdf -o salida

# Solo DOCX, entraes de 2025
python wp_posts_export.py -s https://mi-blog.com -f docx \
    --after 2025-01-01T00:00:00 --before 2026-01-01T00:00:00

# Probar con 5 entraes y guardar l'índiz
python wp_posts_export.py -s https://mi-blog.com --limit 5 --manifest

# Blog priváu autoalloxáu (contraseña d'aplicación de WordPress)
export WP_APP_PASSWORD='abcd efgh ijkl mnop'
python wp_posts_export.py -s https://mi-blog.com -u mi_usuariu \
    --status draft,publish -o priváu

# WordPress.com priváu o borradores (token OAuth)
python wp_posts_export.py -s https://mi-blog.wordpress.com --token "$WP_TOKEN" \
    --status draft -o borradores

# Fonte Unicode personalizada pa PDF
python wp_posts_export.py -s https://mi-blog.com \
    --font /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf
```

Opciones principales (`--help` amuesa toes):

| Opción | Descripción |
|---|---|
| `--site`, `-s` | URL del blog (obligatoria) |
| `--formats`, `-f` | `pdf`, `docx` o dambos (por defeutu dambos) |
| `--output`, `-o` | Carpeta de salida (por defeutu `export`) |
| `--limit` | Númberu máximu d'entraes (0 = toes) |
| `--after` / `--before` | Filtru de dates ISO 8601 |
| `--status` | `publish`, `draft`, `private`… (requier autenticación) |
| `--per-page` | Entraes por petición (máx. 100) |
| `--manifest` | Xenera `manifest.tsv` |
| `--token` | Token OAuth/Bearer |
| `--username` / `--password-env` | Autenticación básica autoalloxada |
| `--font` | TTF pa PDF Unicode |
| `--verbose`, `-v` | Rexistru detalláu |

## Cómo funciona

1. **Detecta** si'l sitiu ye WordPress.com o autoalloxáu.
2. **Recorre** la API REST por páxines (`/wp/v2/posts`, `number`/`offset` o
   `per_page`/`page`) respetando llímites y reintentos.
3. **Normaliza** cada entrada: títulu, data, autor, categoríes, etiquetes,
   estractu y conteníu HTML.
4. **Llimpia** l'HTML y descarga les imáxenes.
5. **Xenera** PDF con ReportLab y DOCX con python-docx.

## Llímites y notes

- Solo s'esporta lo que la API REST espón públicamente. Ensin autenticación
  nun se puen descargar borradores, entraes privaes nin conteníu tres paywall.
- Les entraes protexíes por contraseña nun s'inclúin.
- Los comentarios nun formen parte de la esportación.
- WordPress.com pue llendar les peticiones; el script reintenta con espera.
- Pa idiomes non llatinos en PDF, instala una fonte TTF afayadiza y pásala con
  `--font` (y `--font-cjk`, `--font-cyrillic` o `--font-arabic` si fai falta).
- Usa `--delay` si'l to servidor llenda la tasa de peticiones.

## Pruebes

```bash
python -m unittest discover -s tests -v
```

Les pruebes cubren páxinación, llimpieza d'HTML, llistes y xeneración real de
PDF/DOCX. Tamién se validaron esportaciones reales contra
`en.blog.wordpress.com` y `wordpress.org/news`.

## Espeyu y sincronización

- GitHub (principal): <https://github.com/BENDER35/wp-posts-export>
- GitLab (espeyu): <https://gitlab.com/BENDER_5000/wp-posts-export>

La sincronización ye **automática y bidireccional** mediante GitHub Actions y
GitLab CI (`.github/workflows/mirror.yml` y `.gitlab-ci.yml`), amás d'un
script manual `scripts/mirror_sync.sh`. Consulta la guía pa configuralo.

## Rexistru de cambios

Consulta [CHANGELOG.md](CHANGELOG.md) pa ver les novedaes de cada versión.

## Llicencia

MIT © 2026 BENDER35. Ver [LICENSE](LICENSE).

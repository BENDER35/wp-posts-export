# Guía didáctica · WP Posts Export

**Español** · [English](GUIDE.en.md) · [Asturianu](GUIA_DIDACTICA.ast.md)

Esta guía explica, desde cero, cómo instalar y usar el script para guardar
todas las entradas de un blog WordPress en PDF y DOCX, incluso si el blog es
gratuito, de pago, tiene dominio propio o está autoalojado.

---

## Índice

1. [Qué necesitas](#1-qué-necesitas)
2. [Instalación paso a paso](#2-instalación-paso-a-paso)
3. [Primera exportación](#3-primera-exportación)
4. [Entender la salida](#4-entender-la-salida)
5. [Filtros y formatos](#5-filtros-y-formatos)
6. [Blogs privados y borradores](#6-blogs-privados-y-borradores)
7. [Idiomas y fuentes Unicode](#7-idiomas-y-fuentes-unicode)
8. [Automatizar exportaciones](#8-automatizar-exportaciones)
9. [Cómo funciona por dentro](#9-cómo-funciona-por-dentro)
10. [Solución de problemas](#10-solución-de-problemas)
11. [Seguridad y privacidad](#11-seguridad-y-privacidad)
12. [Pruebas y verificación](#12-pruebas-y-verificación)
13. [Espejo GitHub ↔ GitLab](#13-espejo-github--gitlab)
14. [Preguntas frecuentes](#14-preguntas-frecuentes)

---

## 1. Qué necesitas

- Un ordenador con **Python 3.10 o superior**.
- Conexión a Internet.
- La **URL del blog**. Ejemplos:
  - WordPress.com gratuito: `https://miblog.wordpress.com`
  - WordPress.com de pago con dominio propio: `https://miblog.com`
  - Autoalojado: `https://miblog.com` o `https://miblog.com/blog`
- Opcional: token o contraseña de aplicación si el blog es privado o quieres
  incluir borradores.

> **¿No quieres instalar Python?** Usa la versión Windows autocontenida.
> Descarga el ZIP `win-x64` desde la página de releases y sigue la
> [guía de Windows](WINDOWS.es.md). Las dos versiones aceptan las mismas
> opciones.

Comprueba tu versión de Python:

```bash
python3 --version
```

Si el comando no existe, instala Python desde <https://www.python.org/downloads/>
o con el gestor de paquetes de tu sistema.

---

## 2. Instalación paso a paso

### 2.1. Descargar el proyecto

```bash
git clone https://github.com/BENDER35/wp-posts-export.git
cd wp-posts-export
```

Si no tienes Git, descarga el ZIP desde la página de releases y descomprímelo.

### 2.2. Crear un entorno virtual

Un entorno virtual evita mezclar librerías con el resto del sistema.

Linux / macOS:

```bash
python3 -m venv .venv
source .venv/bin/activate
```

Windows (PowerShell):

```powershell
py -m venv .venv
.venv\Scripts\Activate.ps1
```

Sabrás que está activo porque el prompt muestra `(.venv)`.

### 2.3. Instalar dependencias

```bash
pip install -r requirements.txt
```

Dependencias: `requests`, `beautifulsoup4`, `lxml`, `reportlab`,
`python-docx` y `Pillow`.

### 2.4. Comprobar que funciona

```bash
python -m unittest discover -s tests -v
```

Debes ver `OK` al final. Estas pruebas no necesitan Internet.

### 2.5. Alternativa: versión Windows sin instalar nada

Si estás en Windows y prefieres no instalar Python, descarga
`wp-posts-export-v1.1.0-win-x64.zip` desde las
[releases](https://github.com/BENDER35/wp-posts-export/releases),
descomprímelo y ejecuta `WpPostsExport.exe` desde PowerShell:

```powershell
.\WpPostsExport.exe --site https://en.blog.wordpress.com --output export
```

El ZIP es autocontenido: incluye el runtime de .NET y no necesita instalación.
La guía detallada está en [WINDOWS.es.md](WINDOWS.es.md).

---

## 3. Primera exportación

### 3.1. Blog WordPress.com (gratuito o de pago)

```bash
python wp_posts_export.py --site https://en.blog.wordpress.com --output export
```

El script detecta que es WordPress.com, consulta la API pública, recorre todas
las páginas y genera un PDF y un DOCX por entrada.

> En la versión Windows, sustituye `python wp_posts_export.py` por
> `.\WpPostsExport.exe`. El resto de opciones es idéntico.

### 3.2. Blog autoalojado

```bash
python wp_posts_export.py --site https://wordpress.org/news --output export
```

El script prueba primero `https://wordpress.org/news/wp-json/wp/v2/posts`.
Si responde, usa esa API. También funciona con blogs en subcarpetas.

### 3.3. Ver el progreso

Con `-v` se muestra cada petición HTTP y cada imagen:

```bash
python wp_posts_export.py -s https://mi-blog.com -o export -v
```

Salida típica:

```
INFO Fuente detectada: self_hosted -> https://mi-blog.com/wp-json/wp/v2
INFO Página 1/12: 100 entradas (total acumulado: 100)
INFO [1/248] Mi primera entrada
INFO   -> 123-Mi_primera_entrada.pdf (24512 bytes)
```

---

## 4. Entender la salida

Por cada entrada se crean dos archivos:

```
export/
├── 123-Mi_primera_entrada.pdf
├── 123-Mi_primera_entrada.docx
├── 124-Otra_entrada.pdf
├── 124-Otra_entrada.docx
└── manifest.tsv          # solo con --manifest
```

- El nombre empieza por el **ID** de la entrada para que sea único y ordenable.
- El PDF incluye título, fecha, autor, URL, categorías, etiquetas, extracto,
  cuerpo, imágenes y pie de página con numeración.
- El DOCX usa estilos de Word (Título, Encabezado, Lista, Cita) e hipervínculos
  reales.
- `manifest.tsv` es una tabla con `id`, `title`, `date`, `url`, `status`.
  Se abre con Excel, LibreOffice o cualquier editor de texto.

---

## 5. Filtros y formatos

### Solo un formato

```bash
python wp_posts_export.py -s https://mi-blog.com -f pdf
python wp_posts_export.py -s https://mi-blog.com -f docx
```

### Por fechas

Las fechas usan ISO 8601. El filtro se aplica en el servidor.

```bash
python wp_posts_export.py -s https://mi-blog.com \
    --after 2024-01-01T00:00:00 --before 2025-01-01T00:00:00
```

### Limitar la prueba

```bash
python wp_posts_export.py -s https://mi-blog.com --limit 3 -o prueba
```

`--limit 0` (valor por defecto) significa **todas**.

### Cambiar el tamaño de página

```bash
python wp_posts_export.py -s https://mi-blog.com --per-page 50
```

El máximo habitual de la API es 100. Si tu servidor es lento, baja este valor
y usa `--delay 1`.

---

## 6. Blogs privados y borradores

Sin autenticación solo se exporta contenido público. Para el resto:

### 6.1. Autoalojado: contraseña de aplicación

1. En WordPress ve a **Usuarios → Perfil**.
2. Baja hasta **Contraseñas de aplicación**.
3. Crea una, por ejemplo `export-pdf`, y copia el valor.
4. Exporta:

```bash
export WP_APP_PASSWORD='abcd efgh ijkl mnop'
python wp_posts_export.py -s https://mi-blog.com \
    -u mi_usuario --status draft,publish -o privado
```

El script usa autenticación básica HTTP. No escribas la contraseña en el
historial del shell: por eso se lee de `WP_APP_PASSWORD`.

### 6.2. WordPress.com: token OAuth

WordPress.com requiere un token OAuth con permisos de lectura del blog. Puedes
obtenerlo desde la consola de desarrolladores de WordPress.com o mediante la
app oficial. Después:

```bash
export WP_TOKEN='tu_token'
python wp_posts_export.py -s https://miblog.wordpress.com \
    --token "$WP_TOKEN" --status draft -o borradores
```

> Importante: un token de WordPress.com no sirve para un blog autoalojado, y
> una contraseña de aplicación de un blog autoalojado no sirve para
> WordPress.com.

### 6.3. Estados disponibles

`publish`, `future`, `draft`, `pending`, `private`. Puedes combinar varios en
autoalojado con comas: `--status draft,publish`.

---

## 7. Idiomas y fuentes Unicode

ReportLab incluye fuentes básicas que cubren latín, pero no cirílico, griego,
árabe ni CJK. El script intenta usar automáticamente
`DejaVuSans.ttf` si está instalado.

Para asegurarte:

```bash
# Debian/Ubuntu
sudo apt install fonts-dejavu

# macOS con Homebrew
brew install --cask font-dejavu-sans

# Exportar indicando la fuente
python wp_posts_export.py -s https://mi-blog.com \
    --font /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf
```

Fuentes específicas:

```bash
python wp_posts_export.py -s https://mi-blog.com \
    --font /ruta/DejaVuSans.ttf \
    --font-cjk /ruta/NotoSansCJK-Regular.ttc \
    --font-cyrillic /ruta/DejaVuSans.ttf \
    --font-arabic /ruta/NotoNaskhArabic-Regular.ttf
```

Si una fuente no existe, el script avisa y continúa con la fuente por defecto.

En Windows, las fuentes del sistema están en `C:\Windows\Fonts`. Por ejemplo:

```powershell
.\WpPostsExport.exe -s https://mi-blog.com `
    --font-cyrillic "C:\Windows\Fonts\segoeui.ttf"
```

---

## 8. Automatizar exportaciones

### Linux/macOS con cron

Ejemplo: cada lunes a las 03:00, guardar en `~/backups/blog`.

```cron
0 3 * * 1 cd /home/usuario/wp-posts-export && .venv/bin/python wp_posts_export.py -s https://mi-blog.com -o /home/usuario/backups/blog >> /home/usuario/backups/blog.log 2>&1
```

### Windows con Programador de tareas

Con la versión Python:

- Programa: `C:\ruta\wp-posts-export\.venv\Scripts\python.exe`
- Argumentos: `wp_posts_export.py -s https://mi-blog.com -o C:\backups\blog`
- Iniciar en: `C:\ruta\wp-posts-export`

Con la versión Windows autocontenida:

- Programa: `C:\ruta\wp-posts-export\WpPostsExport.exe`
- Argumentos: `--site https://mi-blog.com --output C:\backups\blog`
- Iniciar en: `C:\ruta\wp-posts-export`

### Con Docker (opcional)

```bash
docker run --rm -v "$PWD/export:/app/export" -w /app python:3.12-slim \
  bash -c "pip install -r requirements.txt && python wp_posts_export.py -s https://mi-blog.com -o export"
```

---

## 9. Cómo funciona por dentro

```
URL del blog
     │
     ▼
┌──────────────────────┐
│ Detección de fuente  │
│  · ¿.wordpress.com?  │
│  · ¿/wp-json/...?    │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ API REST paginada    │
│  number/offset  o    │
│  per_page/page       │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Normalización        │
│  título, fechas,     │
│  términos, HTML      │
└──────────┬───────────┘
           ▼
┌──────────────────────┐
│ Limpieza + imágenes  │
└──────────┬───────────┘
           ▼
     PDF / DOCX / TSV
```

Puntos clave:

- **Detección**: para dominios propios primero se prueba la API autoalojada;
  si no existe, se consulta la API de WordPress.com. Así se evita confundir
  un blog autoalojado con uno de WordPress.com.
- **Paginación**: se usan cabeceras `X-WP-TotalPages` o el tamaño de la
  respuesta para saber cuándo parar.
- **Reintentos**: errores 429 y 5xx se reintentan con espera exponencial.
- **Términos**: las categorías y etiquetas llegan como IDs; el script las
  resuelve a nombres con peticiones adicionales y caché.
- **Imágenes**: se descargan una vez y se reutilizan entre PDF y DOCX de la
  misma entrada.
- **Motores**: la versión Python genera PDF con ReportLab y DOCX con
  python-docx. La versión Windows/.NET usa QuestPDF y Open XML SDK, pero sigue
  el mismo flujo y produce documentos equivalentes.

---

## 10. Solución de problemas

| Síntoma | Causa probable | Solución |
|---|---|---|
| `No se pudo detectar una API WordPress` | URL incorrecta, API desactivada o firewall | Comprueba `https://TU_BLOG/wp-json/wp/v2/posts` en el navegador |
| `HTTP 401` o `403` | Blog privado o API restringida | Usa `--username`/`--password-env` o `--token` |
| `HTTP 404` | Ruta de API distinta o blog en subcarpeta | Prueba la URL completa con `/blog` o `--source self_hosted` |
| `HTTP 429` | Demasiadas peticiones | Añade `--delay 2` y baja `--per-page` |
| PDF sin acentos o con cuadros | Fuente sin glifos | Usa `--font DejaVuSans.ttf` |
| PDF sin imágenes | Imagen WebP/AVIF o URL protegida | Instala Pillow; revisa `-v` para ver el aviso |
| DOCX no abre | Generación interrumpida | Borra el archivo y vuelve a ejecutar |
| Faltan entradas | Filtros activos o límite | Revisa `--after`, `--before`, `--limit` y `--status` |
| `Faltan dependencias` | Entorno virtual no activado | Activa `.venv` y ejecuta `pip install -r requirements.txt` |
| Windows: «no se reconoce WpPostsExport.exe» | No estás en la carpeta o falta `.\` | Usa `.\WpPostsExport.exe` o la ruta completa |
| Windows: SmartScreen bloquea el `.exe` | Ejecutable nuevo sin firma | Verifica el origen y elige «Ejecutar de todas formas» |
| Windows: el `.exe` no arranca | Se movió solo el ejecutable | Mantenlo junto a las DLL y la carpeta `LatoFont` |

Consejo: ejecuta siempre una prueba pequeña con `--limit 2 -v` antes de una
exportación grande.

---

## 11. Seguridad y privacidad

- El script solo envía peticiones al blog indicado y a las URLs de sus
  imágenes. No envía datos a terceros.
- Las credenciales se leen de variables de entorno (`WP_APP_PASSWORD`) o de
  `--token`; no se guardan en disco.
- No subas tokens al repositorio. `.gitignore` excluye `.env` y `export/`.
- Si compartes los PDF/DOCX, recuerda que contienen el contenido completo del
  blog.
- Las contraseñas de aplicación se pueden revocar en cualquier momento desde
  WordPress.

---

## 12. Pruebas y verificación

### Pruebas automáticas

```bash
# Versión Python
python -m unittest discover -s tests -v

# Versión .NET
dotnet test dotnet/WpPostsExport.Tests/WpPostsExport.Tests.csproj -c Release
```

Cubren:

- lectura de campos de la API,
- limpieza de HTML y extracción de imágenes,
- listas ordenadas y no ordenadas,
- paginación de ambos tipos de API,
- generación real de PDF (`%PDF`) y DOCX (`PK`),
- `manifest.tsv`.

### Prueba manual recomendada

```bash
# WordPress.com
python wp_posts_export.py -s https://en.blog.wordpress.com --limit 2 -o /tmp/wp1

# Autoalojado
python wp_posts_export.py -s https://wordpress.org/news --limit 2 -o /tmp/wp2

# Comprobar contenido
pdftotext /tmp/wp1/*.pdf - | head
unzip -l /tmp/wp1/*.docx | grep media
```

En la verificación de este proyecto se generaron PDF y DOCX para entradas
recientes con imágenes, y se comprobó que el texto y las imágenes estaban
presentes.

---

## 13. Espejo GitHub ↔ GitLab

El repositorio se publica en GitHub y se replica en GitLab. La sincronización
es bidireccional y automática:

- **GitHub → GitLab**: workflow `.github/workflows/mirror.yml`.
- **GitLab → GitHub**: pipeline `.gitlab-ci.yml`.
- **Manual**: `scripts/mirror_sync.sh`.

### Configuración (solo mantenedores)

1. Crea un token de GitLab con permiso `write_repository` y guárdalo como
   secreto `GITLAB_TOKEN` en GitHub:

   ```bash
   gh secret set GITLAB_TOKEN
   ```

2. Crea un token de GitHub con permiso `repo` y guárdalo como variable
   `GITHUB_TOKEN` en GitLab (Settings → CI/CD → Variables, enmascarada).

3. Los workflows se ejecutan en cada `push`, cada 6 horas y manualmente.
   Hacen `fetch`, fusionan si el otro remoto va por delante y empujan. Los
   commits de sincronización llevan `[skip ci]` para evitar bucles.

4. Verificación:

   ```bash
   git ls-remote https://github.com/BENDER35/wp-posts-export.git main
   git ls-remote https://gitlab.com/BENDER_5000/wp-posts-export.git main
   ```

   Ambos deben mostrar el mismo commit tras unos minutos.

---

## 14. Preguntas frecuentes

**¿Funciona con la versión gratuita de WordPress.com?**
Sí. La API pública permite leer las entradas publicadas de blogs gratuitos y de
pago.

**¿Necesito Python?**
No si usas la versión Windows: el ZIP `win-x64` es autocontenido. Python solo es
necesario para la versión multiplataforma o para ejecutar sus pruebas.

**¿Y con un dominio propio en WordPress.com?**
Sí. El script detecta el dominio y usa la API de WordPress.com.

**¿Descarga también las páginas?**
No, solo entradas (`posts`). Las páginas (`pages`) son otro tipo de contenido.

**¿Incluye comentarios?**
No. La API de comentarios es independiente y no forma parte de esta herramienta.

**¿Puedo exportar solo unas categorías?**
La versión actual filtra por fecha, estado y límite. Puedes añadir filtros
editando `params` en el script o usando la API directamente.

**¿Se pierden los vídeos incrustados?**
Los `iframe` se eliminan por seguridad. Las imágenes sí se incluyen.

**¿Puedo usarlo comercialmente?**
Sí, la licencia MIT lo permite. Respeta los derechos del contenido del blog.

**¿Dónde están las releases?**
En <https://github.com/BENDER35/wp-posts-export/releases>, con el ZIP del
código, la documentación y el ZIP autocontenido `win-x64` para Windows.
